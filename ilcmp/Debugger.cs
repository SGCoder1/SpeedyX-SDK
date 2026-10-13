using System.Diagnostics;

namespace ilcmp
{
    internal static class Debugger
    {
        private const string Preamble = "[ilcmp]";

        [Conditional("DEBUG")]
        internal static void WriteLine(string message)
        {
            Debug.WriteLine($"{Preamble} {message}");
        }
    }
}
