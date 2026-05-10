using System;
using System.Collections.Generic;
using System.Text;

namespace IL2SG16.Exports
{
    [SGCodeExportPatch(typeof(Console))]
    internal static class ConsoleImpl
    {
        internal static void WriteLine()
        {
        }
    }
}
