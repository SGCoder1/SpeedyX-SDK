using LspTypes;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using StreamJsonRpc;
using System;
using System.Threading.Tasks;

namespace DOS.SDK.Build.Server
{
    internal sealed class UIProgressWorker : IDisposable
    {
        private readonly Guid m_id;
        private readonly JsonRpc m_connection;
        private Exception? m_exception;
        private bool m_disposed;
        private bool m_endSent;
        private readonly JsonSerializer m_serializer;

        internal Guid Token
        {
            get
            {
                ObjectDisposedException.ThrowIf(m_disposed, this);
                if (!IsValid)
                {
                    throw new InvalidOperationException("The token is invalid because the worker state is invalid.");
                }

                return m_id;
            }
        }

        internal bool IsValid => m_exception == null || !m_endSent;

        internal string ErrorMessage => m_exception != null ? m_exception.Message : string.Empty;

        internal UIProgressWorker(JsonRpc rpc) : this(rpc, false)
        {
        }

        internal UIProgressWorker(JsonRpc rpc, bool useCamelCase)
        {
            m_id = Guid.NewGuid();
            m_connection = rpc;
            m_serializer = JsonSerializer.CreateDefault();
            if (useCamelCase)
            {
                m_serializer.ContractResolver = new CamelCasePropertyNamesContractResolver();
            }

            _ = _Initialize();
        }

        internal void NotifyBegin(WorkDoneProgressBegin begin)
        {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            if (!IsValid)
            {
                return;
            }

            NotifyProgress(new() { Token = m_id.ToString(), Value = begin });
        }

        internal void NotifyEnd(WorkDoneProgressEnd end)
        {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            if (!IsValid)
            {
                return;
            }

            NotifyProgress(new() { Token = m_id.ToString(), Value = end });
            m_endSent = true;
        }

        internal void NotifyReport(WorkDoneProgressReport report)
        {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            if (!IsValid)
            {
                return;
            }

            NotifyProgress(new() { Token = m_id.ToString(), Value = report });
        }

        internal void Dispose()
        {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            if (IsValid)
            {
                NotifyEnd(new());
            }

            m_disposed = true;
        }

        private async Task _Initialize()
        {
            try
            {
                NamedArgs args = NamedArgs.Create(new WorkDoneProgressCreateParams() { Token = m_id.ToString() });
                await m_connection.InvokeWithParameterObjectAsync(
                    "window/workDoneProgress/create",
                    args);
            }
            catch (RemoteMethodNotFoundException ex)
            {
                m_exception = ex;
            }
        }

        private void NotifyProgress(ProgressParams<SumType<WorkDoneProgressBegin, WorkDoneProgressReport, WorkDoneProgressEnd>> param)
        {
            NamedArgs args = NamedArgs.Create(param);
            _ = m_connection.NotifyWithParameterObjectAsync("$/progress", args);
        }

        void IDisposable.Dispose() => Dispose();
    }
}
