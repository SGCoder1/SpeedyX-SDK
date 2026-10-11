using DOS.SDK.IO;
using DOS.SDK.Runtime;
using DOS.SDK.Runtime.Structs;
using DOS.SDK.System;
using SysExtensions;
using System;
using System.Runtime.CompilerServices;
using System.Text;

namespace mkdisk
{
    internal class VirtualPath
    {
        internal int PartitionIndex { get; }

        internal string Path
        {
            get
            {
                if (field[0] == '/')
                {
                    field = string.Concat("R:", field);
                }

                return field;
            }
        }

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
        internal static SGFileStream Open(string virtualPath)
        {
            VirtualPath vpReader = new(virtualPath);

            var partitions = Emulator.Active.Disk.Partitions;
            if (vpReader.PartitionIndex >= partitions.Length)
            {
                ColorizedConsole.WriteLine($"Partition index is out of range. (You have {partitions.Length} partitions.)", ConsoleColor.Red);
                return null;
            }

            return new(partitions[vpReader.PartitionIndex], vpReader.Path, FilePermission.ReadWrite, 512);
        }

        internal static FileSystemItemEntry GetDirectory(string virtualPath, out int partionIndex, out DOSPtr pReusableSector)
        {
            partionIndex = -1;
            pReusableSector = DOSPtr.Zero;

            VirtualPath vpReader = new(virtualPath);
            Partition[] partitions = Emulator.Active.Disk.Partitions;

            if (!Checks.CheckPartitionAccess(partitions, vpReader.PartitionIndex))
            {
                return default;
            }

            DOSPtr pDirectoryEntry = Marshaller.Malloc(64);
            Partition partition = partitions[vpReader.PartitionIndex];
            if (!partition.FileSystem.LookupDirectory(vpReader.Path, pDirectoryEntry))
            {
                ColorizedConsole.WriteLine($"Virtual directory does not exist.", ConsoleColor.Red);
                return default;
            }

            pReusableSector = pDirectoryEntry;
            partionIndex = vpReader.PartitionIndex;
            return (FileSystemItemEntry)(DOSPtr<FileSystemItemEntry>)pDirectoryEntry;
        }

        internal static VirtualPathInfo[] ListDirectories(FileSystemItemEntry entry, int partitionIdx, DOSPtr pReusableSector)
        {
            if (entry.entrySectorCount == 0)
            {
                return [];
            }

            DynamicSafeArray<VirtualPathInfo> paths = [];
            paths.Preallocate(4);

            Partition partition = Emulator.Active.Disk.Partitions[partitionIdx];
            for (uint i = 0; i < entry.entrySectorCount; i++)
            {
                partition.Read(pReusableSector, entry.startEntrySector + i, 1);
                
                InlineArray2<FileSystemItemEntry> inlEntries = Marshaller.As<InlineArray2<FileSystemItemEntry>>(pReusableSector);
                for (int _i = 0; _i < 2; _i++)
                {
                    ref readonly FileSystemItemEntry tmp = ref inlEntries[_i];
                    if (tmp.attributes == 0)
                    {
                        break;
                    }
                    
                    paths.Add(new() { name = Encoding.ASCII.GetString(tmp.name), folder = (tmp.attributes & FileSystemAttribute.Directory) != 0 });

                    if (tmp.extentSector != 0 && _i == 1)
                    {
                        partition.Read(pReusableSector, tmp.extentSector, 1);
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
