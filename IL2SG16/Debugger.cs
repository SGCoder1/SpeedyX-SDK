using System.Diagnostics;

namespace IL2SG16
{
    internal static class Debugger
    {
        private const string Preamble = "[IL2SG16]";

        [Conditional("DEBUG")]
        internal static void WriteLine(string message)
        {
            Debug.WriteLine($"{Preamble} {message}");
        }
    }
}
