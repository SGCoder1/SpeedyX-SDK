using DOS.SDK.Build.Server.MissingProtocol;
using StreamJsonRpc;

namespace DOS.SDK.Build.Server
{
    internal sealed class UIProgressWorker : IDisposable
    {
        private readonly Guid m_id;
        private readonly JsonRpc m_connection;
        private RemoteInvocationException? m_exception;
        private bool m_disposed;
        private readonly bool m_endSent;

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

        internal bool IsValid => m_exception == null;

        internal string ErrorMessage => m_exception != null ? m_exception.Message : string.Empty;

        internal UIProgressWorker(JsonRpc rpc)
        {
            m_id = Guid.NewGuid();
            m_connection = rpc;
            _ = _Initialize();
        }

        internal void Dispose()
        {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            if (!m_endSent && m_exception != null)
            {

            }

            m_disposed = true;
        }

        private async Task _Initialize()
        {
            try
            {
                await m_connection.InvokeWithParameterObjectAsync(
                    "window/workDoneProgress/create",
                    new WorkDoneProgressCreateParams() { Token = m_id.ToString() });
            }
            catch (RemoteInvocationException ex)
            {
                m_exception = ex;
            }
        }

        void IDisposable.Dispose() => Dispose();
    }
}
