using System;

namespace ilcmp.Exports
{
    [SGCodeExportPatch(typeof(Console))]
    internal static class ConsoleImpl
    {
        internal static void WriteLine()
        {
        }
    }
}
