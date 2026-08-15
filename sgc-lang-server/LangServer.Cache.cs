using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Server;
using DOS.SDK.Build.Syntax.Emit;
using DOS.SDK.Build.Syntax.Intermediate;
using DOS.SDK.Build.Syntax.Noding;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace sgc_lang_server
{
    partial class SGCodeLangServer
    {
        private readonly ManualResetEventSlim m_cacheLockNotEntered = new(true);
        private readonly Lock m_cacheLock = new();

        private void CreateCache()
        {
            using UIProgressWorker worker = CreateUIProgress();
            if (!string.IsNullOrEmpty(worker.ErrorMessage))
            {
                SGCLogger.WriteLine("Progress failed with this exception: " + worker.ErrorMessage);
            }

            if (worker.IsValid)
            {
                NotifyProgressBegin(worker.Token, new() { Title = "Starting IntelliSense", Message = "Building cache.", Cancellable = false, Percentage = 0 });
            }

            try
            {
                SyntaxTree tree = m_uriDocuments[0].tree;
                for (int i = 1; i < m_uriDocuments.Length; i++)
                {
                    tree = SyntaxTree.Concat(tree, m_uriDocuments[i].tree);
                }

                m_reader?.UnloadAllDependencies(); // unload everything before crossing over. this is going to be the main performance drop

                m_manager = new();
                m_cache = CacheManager.ConstructCache(tree, string.Empty);
                m_reader = new(in m_cache);

                int length = m_uriDocuments.Length;
                for (int i = 0; i < length; i++)
                {
                    try
                    {
                        if (worker.IsValid)
                        {
                            NotifyProgressReport(worker.Token, new() { Message = "Building cache.", Cancellable = false, Percentage = (uint)AsProgress(i, length) });
                        }

                        IRTree _ = IRTree.CreateFrom(m_uriDocuments[i].tree);
                        _.Destroy();
                    }
                    catch (NonexistentTypeException)
                    {
                    }
                    catch (Exception ex)
                    {
                        m_reader.ClearLocalDefinitions();
                        SGCLogger.WriteLine($"Contextualization failed in file: {m_cache.currentPath}.");
                        SGCLogger.WriteLine("Exception: " + ex.ToString());
                    }
                }

                if (worker.IsValid)
                {
                    NotifyProgressEnd(worker.Token, new());
                }
    
                m_reader.ClearLocalDefinitions();
                m_cacheReady.SetResult(true);
            }
            catch (Exception)
            {
                m_cacheReady.TrySetResult(false);
                if (worker.IsValid)
                {
                    NotifyProgressEnd(worker.Token, new() { Message = "Could not create cache." });
                }
            }

            ReadOnlySpan<Problem> probs = m_cache.problems?.ToArray();
            if (probs.Length > 0)
            {
                _WriteErrors(probs);
            }
        }

        private void EndCacheThread()
        {
            m_caching = false;
            m_cacheDirtyEvent.Set();
            m_docCacheThread.Join();
        }

        private void PushCaches()
        {
            while (m_caching)
            {
                m_cacheDirtyEvent.Wait();
                m_cacheLockNotEntered.Wait();  // cant afford to write cache while another thread reads it

                if (!m_caching)
                    break; // last check

                lock (m_cacheLock)
                {
                    CreateCache();
                    m_cacheDirtyEvent.Reset();
                }
            }
        }

        private void StartCacheThread()
        {
            m_caching = true;
            m_docCacheThread.Start();
        }

        private async Task<bool> WaitForCacheReady()
        {
            try
            {
                await m_cacheReady.Task.WaitAsync(TimeSpan.FromMilliseconds(1000));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private async Task<bool> AcquireCacheLock()
        {
            if (!m_cacheLockNotEntered.IsSet || m_cacheDirtyEvent.IsSet)
            {
                return false;
            }

            bool ready = await WaitForCacheReady();
            if (ready)
            {
                m_cacheLock.Enter();
                m_cacheLockNotEntered.Reset();
            }

            return true;
        }

        private void ReleaseCacheLock()
        {
            if (m_cacheLockNotEntered.IsSet)
            {
                return;
            }

            m_cacheLock.Exit();
            m_cacheLockNotEntered.Set();
        }

        private static double AsProgress(int min, int max)
        {
            double value = ((double)min / (double)max) * 100;
            return value;
        }
    }
}
