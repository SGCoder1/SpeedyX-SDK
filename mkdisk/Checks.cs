using mkdisk.IO;
using SysExtensions;
using System;

namespace mkdisk
{
    internal static class Checks
    {
        internal static bool CheckPartitionAccess(DiskStream stream, int partitionIndex)
        {
            if (partitionIndex >= stream.PartitionCount)
            {
                ColorizedConsole.WriteLine($"Partition index is out of range. (You have {stream.PartitionCount} partition(s).)", ConsoleColor.Red);
                return false;
            }

            return true;
        }

        internal static bool CheckFormattable(DiskStream stream)
        {
            if (0 == stream.PartitionCount)
            {
                ColorizedConsole.WriteLine("You don't have any partitions to format.", ConsoleColor.Red);
                return false;
            }

            return true;
        }
    }
}
