using System;
using System.Collections.Generic;
using System.Text;

namespace sgasm_lang_server
{
    internal static class ASMLogger
    {
        internal static void WriteLine(string message)
        {
            // Safest place to write to
            Console.Error.WriteLine("[sgasm]: " + message);
        }
    }
}
