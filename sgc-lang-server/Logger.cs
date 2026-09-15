using System;

namespace sgc_lang_server
{
    internal static class SGCLogger
    {
        internal static void WriteLine(string message)
        {
            // Safest place to write to
            Console.Error.WriteLine(message);
        }

        internal static void WriteColorTest()
        {
            Console.Error.WriteLine("\x1b[31mRED TEST\x1b[0m");
        }
    }
}
