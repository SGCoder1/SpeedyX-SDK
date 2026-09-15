using DOS.SDK.IO;
using DOS.SDK.Runtime;
using DOS.SDK.Runtime.Structs;
using DOS.SDK.System;
using SysExtensions;
using System;
using System.Collections.Concurrent;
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

        internal static VirtualPathInfo[] ListDirectories(FileSystemItemEntry entry, int partition, DOSPtr pReusableSector)
        {
            if (entry.entrySectorCount == 0)
            {
                return [];
            }

            VirtualPathInfo[] paths = new VirtualPathInfo[entry.entrySectorCount];
            for (uint i = 0; i < entry.entrySectorCount; i++)
            {
                Emulator.Active.Disk.Partitions[partition].Read(pReusableSector, entry.startEntrySector + i, 1);
                FileSystemItemEntry tmp = Marshaller.As<FileSystemItemEntry>(pReusableSector);
                ref var info = ref paths[i];

                info.path = Encoding.ASCII.GetString(tmp.name);
                info.folder = (tmp.attributes & FileSystemAttribute.Directory) != 0;
            }

            return paths;
        }
    }

    internal struct VirtualPathInfo
    {
        internal string path;
        internal bool folder;
    }
}
