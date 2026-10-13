using DOS.SDK.IO;
using DOS.SDK.Runtime.Structs;
using mkdisk.IO;
using SysExtensions;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace mkdisk
{
    internal class VirtualPath
    {
        internal int PartitionIndex { get; }

        internal string Path { get; }

        internal VirtualPath(string value)
        {
            // FORMAT: [$PT0/DIR0/DIR1/.../FILE]

            int directorySeparatorIndex = value.IndexOf('/');
            if (directorySeparatorIndex < 0)
            {
                throw new ArgumentException($"The virtual path was formatted incorrectly. (vpath: {value})");
            }

            string partitionPrefix = value.Substring(0, 3);
            if (partitionPrefix != "$PT")
            {
                throw new ArgumentException($"Invalid virtual path. Partition prefix not found.");
            }

            string strPartitionIndex = value.Substring(3, directorySeparatorIndex - 3);
            if (!int.TryParse(strPartitionIndex, out var result0))
            {
                throw new ArgumentException($"Invalid virtual path. Partition index must be an integer. ('{strPartitionIndex}' invalid in vpath '{value}')");
            }

            PartitionIndex = result0;
            Path = value.Substring(directorySeparatorIndex);
        }
    }

    internal static class VirtualPathReader
    {
        internal static FileSystemItemEntry GetDirectory(DiskStream stream, string virtualPath, out int partionIndex)
        {
            partionIndex = -1;

            VirtualPath vpReader = new(virtualPath);
            if (!Checks.CheckPartitionAccess(stream, vpReader.PartitionIndex))
            {
                return default;
            }

            PartitionView partition = stream.ViewPartition(vpReader.PartitionIndex);
            if (!partition.ReadDirectory(vpReader.Path, out FileSystemItemEntry directory))
            {
                ColorizedConsole.WriteLine($"Virtual directory does not exist.", ConsoleColor.Red);
                return default;
            }

            partionIndex = vpReader.PartitionIndex;
            return directory;
        }

        internal static VirtualPathInfo[] ListDirectories(DiskStream stream, FileSystemItemEntry entry, int partitionIdx)
        {
            if (entry.entrySectorCount == 0)
            {
                return [];
            }

            DynamicSafeArray<VirtualPathInfo> paths = [];
            paths.Preallocate(4);

            Span<byte> buffer = stackalloc byte[Disk.SectorSize];
            PartitionView view = stream.ViewPartition(partitionIdx);

            for (uint i = 0; i < entry.entrySectorCount; i++)
            {
                view.Read(buffer, entry.startEntrySector + i);
                InlineArray2<FileSystemItemEntry> entriesRef = MemoryMarshal.Read<InlineArray2<FileSystemItemEntry>>(buffer);

                for (int _i = 0; _i < 2; _i++)
                {
                    FileSystemItemEntry tmp = entriesRef[_i];
                    if (tmp.attributes == 0)
                    {
                        break;
                    }

                    paths.Add(new() { name = Encoding.ASCII.GetString(tmp.name), folder = (tmp.attributes & FileSystemAttribute.Directory) != 0 });

                    if (tmp.extentSector != 0 && _i == 1)
                    {
                        view.Read(buffer, tmp.extentSector);
                        continue;
                    }
                }
            }

            return paths;
        }
    }

    internal struct VirtualPathInfo
    {
        internal string name;
        internal bool folder;
    }
}
