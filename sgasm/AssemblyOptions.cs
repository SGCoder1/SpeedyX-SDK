using System;

namespace sgasm
{
    internal static class Exts
    {
        // Returns the first occurence of the found value
        // ==============================================
        // Found: The index of the array
        internal static int IndexOf<T>(this T[] array, T value) => Array.IndexOf(array, value);

        // Returns the first occurence of the found value
        // ==============================================
        // Found: The index of the array
        internal static int IndexOf<T>(this T[] array, params T[] valueArray)
        {
            foreach (var value in valueArray)
            {
                int i = Array.IndexOf(array, value);

                if (i > -1) return i;
            }

            return -1;
        }
    }
}
