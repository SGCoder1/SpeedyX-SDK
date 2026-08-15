using System.Diagnostics;

namespace sgcc
{
    internal static class InternalCompilerDebugger
    {
        internal static void WriteImproperDecl(string line, string word, int lineIndex, int wordIndex)
        {
            Debug.WriteLine($"Line: {line} - {lineIndex + 1}, Word: {word} at index {wordIndex}");
            Debug.WriteLine("");
        }

        internal static void WriteMethodInfo(string mIdentifier, string mParams)
        {
            Debug.WriteLine($"Method CodeWord: {mIdentifier}");
            Debug.WriteLine($"Method Params: {mParams}");
        }
    }
}
