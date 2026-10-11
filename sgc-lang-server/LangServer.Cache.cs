using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Server;
using DOS.SDK.Build.Syntax.Emit;
using DOS.SDK.Build.Syntax.Intermediate;
using DOS.SDK.Build.Syntax.Noding;
using LspTypes;
using Microsoft.VisualStudio.Threading;
using SysExtensions;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace sgc_lang_server
{
    partial class SGCodeLangServer
    {
        private readonly AsyncReaderWriterLock m_cacheLock = new(true);
        private readonly ManualResetEventSlim m_cacheDirtyEvent = new(false);
        private CancellationToken m_cacheToken;

        private async void CreateCache(CancellationToken _0)
        {
            using UIProgressWorker worker = CreateUIProgress(true);
            if (!string.IsNullOrEmpty(worker.ErrorMessage))
            {
                SGCLogger.WriteLine("Progress failed with this exception: " + worker.ErrorMessage);
            }

            worker.NotifyBegin(new() { Title = "Starting IntelliSense", Message = "Building cache.", Cancellable = false, Percentage = 0 });
                
            ref CompilerCache cmpCache = ref m_cacheRef.Value;

            try
            {
                if (m_uriDocuments.Length == 0)
                {
                    m_cacheRef.Value.locals = [];
                    m_manager = new();
                    m_reader = new(m_cacheRef);
                    return;
                }

                SyntaxTree tree = m_uriDocuments[0].tree;
                for (int i = 1; i < m_uriDocuments.Length; i++)
                {
                    tree = SyntaxTree.Concat(tree, m_uriDocuments[i].tree);
                }

                m_reader?.UnloadAllDependencies(); // unload everything before crossing over. this is going to be the main performance drop

                m_manager = new();
                m_cacheRef = CacheManager.ConstructCache(tree, string.Empty);
                m_reader = new(m_cacheRef);

                cmpCache = ref m_cacheRef.Value;
                int length = m_uriDocuments.Length;
                for (int i = 0; i < length; i++)
                {
                    try
                    {
                        worker.NotifyReport(new() { Message = "Building cache.", Cancellable = false, Percentage = (uint)AsProgress(i, length) });

                        IRTree _ = IRTree.CreateFrom(m_uriDocuments[i].tree);
                        _.Destroy();
                    }
                    catch (NonexistentTypeException)
                    {
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                    catch (Exception ex)
                    {
                        m_reader.ClearLocalDefinitions();
                        LogMessage(new() { Message = $"Contextualization failed in file: {cmpCache.currentPath}", MessageType = MessageType.Error });
                        LogMessage(new() { Message = $"Exception logged: {ex}", MessageType = MessageType.Error });
                    }
                }

                m_reader.ClearLocalDefinitions();
                m_cacheReady.SetResult(true);
            }
            catch (Exception)
            {
                m_cacheReady.TrySetResult(false);
                worker.NotifyEnd(new() { Message = "Could not create cache." });
            }

            ReadOnlySpan<Problem> probs = ProblemReporter.Active.Diagnostics;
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

        private async void PushCaches()
        {
            while (m_caching)
            {
                try
                {
                    m_cacheDirtyEvent.Wait(m_cacheToken);
                    if (!m_caching)
                    {
                        // last check
                        break;
                    }
                }
                catch
                {
                    m_cacheToken = default;
                    continue;
                }

                using (await m_cacheLock.WriteLockAsync(m_cacheToken))
                {
                    try
                    {
                        CreateCache(m_cacheToken);
                        m_cacheDirtyEvent.Reset();
                    }
                    catch (OperationCanceledException)
                    {
                        m_cacheToken = default;
                        continue;
                    }
                    finally
                    {
                        _ = PushAll();
                    }
                }
            }
        }

        private void StartCacheThread()
        {
            m_caching = true;
            m_docCacheThread.Start();
        }

        private async Task<bool> WaitForCacheReady(bool longAsPossible = false)
        {
            try
            {
                TimeSpan span = TimeSpan.FromSeconds(longAsPossible ? 10 : 1);
                await m_cacheReady.Task.WaitAsync(span);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void SetCacheCancellationToken(CancellationToken token) => m_cacheToken = token;

        private async Task<CacheLockScope> TryAcquireCacheLock() => await TryAcquireCacheLock(false);

        private async Task<CacheLockScope> TryAcquireCacheLock(bool longAsPossible) => await TryAcquireCacheLock(longAsPossible, CancellationToken.None);

        private async Task<CacheLockScope> TryAcquireCacheLock(bool longAsPossible, CancellationToken token = default)
        {
            AsyncReaderWriterLock.Releaser releaser;
            try
            {
                if (!await _AcquireLock(longAsPossible))
                {
                    return default;
                }

                releaser = await m_cacheLock.ReadLockAsync(longAsPossible ? default : token);
            }
            catch
            {
                return default;
            }

            return new CacheLockScope(releaser);

            async Task<bool> _AcquireLock(bool longAsPossible)
            {
                bool ready = await WaitForCacheReady(longAsPossible);
                return ready;
            }
        }

        private static double AsProgress(int min, int max)
        {
            double value = (min / (double)max) * 100;
            return value;
        }

        private struct CacheLockScope : IDisposable
        {
            private AsyncReaderWriterLock.Releaser m_lock;

            internal readonly bool HasValidLock => !m_lock.IsDefault();

            internal CacheLockScope(AsyncReaderWriterLock.Releaser releaserHold)
            {
                m_lock = releaserHold;
            }

            internal void Dispose()
            {
                if (!HasValidLock)
                {
                    // Since the underlying lock will be reused,
                    // do not dispose.
                    return;
                }

                m_lock.Dispose();
                m_lock = default;
            }

            void IDisposable.Dispose() => this.Dispose();
        }
    }
}
