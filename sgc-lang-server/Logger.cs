using System;

namespace sgc_lang_server
{
    internal static class Logger
    {
        internal static void WriteLine(string message)
        {
            // Safest place to write to
            Console.Error.WriteLine("[sgcc]: " + message);
        }
    }
}
