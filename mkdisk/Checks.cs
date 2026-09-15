using DOS.SDK.IO;
using SysExtensions;
using System;

namespace mkdisk
{
    internal static class Checks
    {
        internal static bool CheckPartitionAccess(ReadOnlySpan<Partition> partitions, int partitionIndex)
        {
            if (partitionIndex >= partitions.Length)
            {
                ColorizedConsole.WriteLine($"Partition index is out of range. (You have {partitions.Length} partition(s).)", ConsoleColor.Red);
                return false;
            }

            return true;
        }

        internal static bool CheckFormattable(ReadOnlySpan<Partition> partitions)
        {
            if (0 == partitions.Length)
            {
                ColorizedConsole.WriteLine("You don't have any partitions to format.", ConsoleColor.Red);
                return false;
            }

            return true;
        }
    }
}
