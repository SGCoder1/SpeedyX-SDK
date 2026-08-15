using DOS.SDK.Debugging;
using DOS.SDK.Runtime;
using System;
using System.Diagnostics;

namespace sgvmemulator
{
    internal class InternalDebuggerClient : IDebuggerClient
    {
        DebuggerResponse IDebuggerClient.OnExecutionStop(SystemState state)
        {
            Debugger.Break();
            throw new NotImplementedException();
        }
    }
}
