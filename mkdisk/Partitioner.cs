using DOS.SDK.IO;
using DOS.SDK.Runtime.Structs;
using DOS.SDK.System;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace mkdisk
{
    internal static class Partitioner
    {
        internal static DiskPartitionEntry GetBootablePartition()
        {
            // Sector sizes are 128 bytes with a maximum of 8
            // partitions. All of it will be compressed into
            // sector 2.

            DiskPartitionEntry entry = default;
            entry.startSector = 3;
            entry.endSector = 8;    // includes the sector itself: length = (end - start) + 1
            entry.flags = 0x10;
            return entry;
        }

        internal static FileSystemEntry GetFileSystem(DiskPartitionEntry entry)
        {
            byte[] fsmagic = Encoding.ASCII.GetBytes("SGFS");

            FileSystemEntry fsentry = default;
            fsentry.magic = Unsafe.As<byte, uint>(ref fsmagic[0]);
            fsentry.rootDirSector = entry.startSector + 2u;
            fsentry.clusterSize = 128;
            fsentry.bitmapStart = entry.startSector + 1u;  // base + bitmapStart
            fsentry.bitmapBytes = (entry.endSector - entry.startSector + 7) / 8;
            return fsentry;
        }

        internal static unsafe DirectoryEntry CreateDirectory(
            FileStream stream,
            DiskPartitionEntry entry,
            FileSystemEntry fs)
        {
            uint sector = entry.startSector + fs.bitmapStart;
            byte[] sectorBuffer = new byte[Disk.SectorSize];

            stream.ReadSector(sectorBuffer, sector, 1);
            
            sectorBuffer[0] = BitMasker.MaskBit(sectorBuffer[0], 7);
            stream.WriteToSector(sectorBuffer, sector, 1);

            DirectoryEntry dir = default;
            dir.attributes = 0x10u;

            // Assign both sectors the possible values. File or
            // subdirectory creations will resolve the parent.
            dir.startDirectorySector = fs.rootDirSector + 1u;
            dir.startFileSector = dir.startDirectorySector;
            return dir;
        }

        internal static unsafe DirectoryEntry CreateDirectory(ref DirectoryEntry parent, string name)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, 16, nameof(name));

            parent.numberOfDirectories++;
            parent.startFileSector = 0;

            DirectoryEntry sub = new() { attributes = 0x10u };
            sub.startFileSector = parent.startDirectorySector + 1u;
            sub.startDirectorySector = sub.startFileSector;

            StructFactory.CopyToFixedField(name, ref sub.name[0], 16, name.Length);
            return sub;
        }

        internal static unsafe FileEntry CreateFile(ref DirectoryEntry parent, string name)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, 16, nameof(name));

            parent.numberOfFiles++;
            parent.startDirectorySector = 0;

            FileEntry file = new() { attributes = 0x10u, startDataSector = parent.startFileSector + 1 };
            StructFactory.CopyToFixedField(name, ref file.name[0], 16, name.Length);
            return file;
        }
    }
}
