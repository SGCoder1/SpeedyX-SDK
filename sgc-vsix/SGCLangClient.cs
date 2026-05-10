using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.LanguageServer.Client;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Threading;
using Microsoft.VisualStudio.Utilities;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Process = System.Diagnostics.Process;
using Thread = System.Threading.Thread;

namespace sgc_vsix
{
#if _VS_LSP_FULLY_SUPPORTED // Visual Studio doesn't fully provide colors for all LSP semantic token types. Therefore, this side of the VSIX can no longer go on.
    [Export(typeof(ILanguageClient))]
    [ContentType("sgc")]
    [Name("SGCode")]
    internal sealed class SGCLangClient : ILanguageClient
    {
        private StreamWriter m_stdoutCache;
        private Process m_process;

        string ILanguageClient.Name => "SG Code";

        IEnumerable<string> ILanguageClient.ConfigurationSections => null;

        object ILanguageClient.InitializationOptions => null;

        IEnumerable<string> ILanguageClient.FilesToWatch => null;

        bool ILanguageClient.ShowNotificationOnInitializeFailed => true;

        public event AsyncEventHandler<EventArgs> StartAsync;
        public event AsyncEventHandler<EventArgs> StopAsync;

        async Task<Connection> ILanguageClient.ActivateAsync(CancellationToken token)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(token);

            string dir = Path.GetDirectoryName(typeof(SGCLangClient).Assembly.Location);
            string path = Path.Combine(dir, "Server", "sgc-lang-server.exe");

            if (!File.Exists(path))
            {
            }

            m_process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = path,
                    ErrorDialog = true,
                    UseShellExecute = false,
                    CreateNoWindow = false,
                    RedirectStandardOutput = true,
                    RedirectStandardInput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(path)
                }
            };

            m_process.ErrorDataReceived += P_ErrorDataReceived;
            m_process.Start();
            m_process.BeginErrorReadLine();

#if DEBUG
            DTE2 dte = (DTE2)Package.GetGlobalService(typeof(DTE));
            var dbg = (Debugger2)dte.Debugger;
            Process2 target = null;

            try
            {
                for (int i = 0; i < 20 && target == null; i++)
                {
                    foreach (Process2 p in dbg.LocalProcesses)
                    {
                        if (p.ProcessID == m_process.Id)
                        {
                            target = p;
                            break;
                        }
                    }

                    if (target == null)
                        Thread.Sleep(100);
                }

                target?.Attach();
            }
            catch (Exception ex)
            {
                WriteLog($"There was a internal error when adding a debugger.");
                WriteLog(ex.ToString());
                throw;
            }
#endif

            return new Connection(m_process.StandardOutput.BaseStream, m_process.StandardInput.BaseStream);
        }

        private void P_ErrorDataReceived(object sender, DataReceivedEventArgs e)
        {
            WriteLog(e.Data);
        }

        private void WriteLog(string data)
        {
            if (m_stdoutCache == null)
            {
                string tmpDir = Path.Combine(Path.GetTempPath(), "sgc-lsp-temp");
                if (!Directory.Exists(tmpDir))
                {
                    Directory.CreateDirectory(tmpDir);
                }

                string logPath = Path.Combine(tmpDir, "stdout.txt");
                m_stdoutCache = new StreamWriter(File.Create(logPath));
            }

            m_stdoutCache.WriteLine(data);
            m_stdoutCache.Flush();
        }

        async Task ILanguageClient.OnLoadedAsync() => await StartAsync.InvokeAsync(this, EventArgs.Empty);

        Task ILanguageClient.OnServerInitializedAsync() => Task.CompletedTask;

        Task<InitializationFailureContext> ILanguageClient.OnServerInitializeFailedAsync(ILanguageClientInitializationInfo initializationState)
        {
            m_stdoutCache?.Dispose();
            return Task.FromResult<InitializationFailureContext>(null);
        }
    }
#endif
}
