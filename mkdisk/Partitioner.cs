using DOS.SDK.IO;
using DOS.SDK.Runtime.Structs;
using mkdisk.Exceptions;
using mkdisk.IO;
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace mkdisk
{
    internal static partial class Partitioner
    {
        internal static string TranslatePath(string fsPath, string workingDirectory)
        {
            string translatedFsPath = Path.GetRelativePath(workingDirectory, fsPath);
            return Path.Combine("/", translatedFsPath.Replace('\\', '/'));
        }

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
            ReadOnlySpan<byte> fsmagic = "SGFS"u8;

            FileSystemEntry fsentry = default;
            fsentry.magic = MemoryMarshal.AsRef<uint>(fsmagic);
            fsentry.rootDirSector = entry.startSector + 1u;
            fsentry.clusterSize = 128;
            return fsentry;
        }

        internal static FileSystemItemEntry CreateRootDirectory(FileSystemEntry fileSystem)
        {
            FileSystemItemEntry dir = default;
            dir.attributes = FileSystemAttribute.Normal | FileSystemAttribute.Directory;

            // Assign both sectors the possible values. File or
            // subdirectory creations will resolve the parent.
            dir.creation = DateTime.Now;
            dir.lastWrite = dir.creation;
            dir.startEntrySector = fileSystem.rootDirSector + 1u;
            dir.entrySectorCount = 1;
            return dir;
        }

        internal static FileSystemItemEntry CreateDirectory(ref FileSystemItemEntry parent, string name)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, 16, nameof(name));
            if ((parent.attributes & FileSystemAttribute.Directory) == 0)
            {
                throw new ArgumentException("Parent entry must be a directory.", nameof(parent));
            }

            if (parent.startEntrySector == 0)
            {
                throw new ArgumentException("Parent directory entry must already have a sector. This entry is corrupted.");
            }

            uint size = (uint)Marshal.SizeOf<FileSystemItemEntry>();
            Debug.Assert(size == 64);

            parent.numberOfSubItems++;

            FileSystemItemEntry sub = default;
            sub.attributes = FileSystemAttribute.Normal | FileSystemAttribute.Directory;
            sub.startEntrySector = parent.startEntrySector + parent.entrySectorCount;
            sub.creation = DateTime.Now;
            sub.lastWrite = sub.creation;
            sub.entrySectorCount = 1;

            Span<byte> src = Encoding.ASCII.GetBytes(name);
            src.CopyTo(sub.name);
            return sub;
        }

        internal static FileSystemItemEntry CreateFile(ref FileSystemItemEntry parent, string name)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, 16, nameof(name));
            if ((parent.attributes & FileSystemAttribute.Directory) == 0)
            {
                throw new ArgumentException("Parent entry must be a directory.", nameof(parent));
            }

            if (parent.startEntrySector == 0)
            {
                throw new ArgumentException("Parent directory entry must already have a sector. This entry is corrupted.");
            }

            uint size = (uint)Marshal.SizeOf<FileSystemItemEntry>();
            Debug.Assert(size == 64);

            parent.numberOfSubItems++;

            FileSystemItemEntry sub = default;
            sub.attributes = FileSystemAttribute.Normal;
            sub.startEntrySector = parent.startEntrySector + parent.entrySectorCount;
            sub.creation = DateTime.Now;
            sub.lastWrite = sub.creation;

            Span<byte> src = Encoding.ASCII.GetBytes(name);
            src.CopyTo(sub.name);
            return sub;
        }

        internal static void EditFile(DiskWriter writer, ref FileSystemWriteInfo info, ReadOnlySpan<byte> sectorAlignedBuffer)
        {
            ArgumentNullException.ThrowIfNull(writer, nameof(writer));
            MisalignedBufferException.ThrowIfMisaligned(sectorAlignedBuffer);

            if ((info.entry.attributes & FileSystemAttribute.Directory) != 0)
            {
                throw new ArgumentException("Entry must be a file.", nameof(info));
            }

            if (info.entry.startEntrySector == 0)
            {
                CreateNewFileInternal(writer, ref info, sectorAlignedBuffer);
                return;
            }

            Span<byte> entrySectorBuffer = new byte[Disk.SectorSize];
            writer.ReadSectorRaw(entrySectorBuffer, info.entry.startEntrySector);

            FileDataEntry data = MemoryMarshal.AsRef<FileDataEntry>(entrySectorBuffer);

            uint sectorLength = (uint)(sectorAlignedBuffer.Length / Disk.SectorSize);
            uint remaining = sectorLength - data.dataSectorCount;
            uint writing = sectorLength - remaining;

            if (sectorLength > data.dataSectorCount)
            {
                CreateNewExtentInternal(writer, ref info, data, sectorAlignedBuffer);
                return;
            }

            writer.WriteSectorRaw(sectorAlignedBuffer.Slice(0, (int)(writing * Disk.SectorSize)), data.startDataSector);
            writer.WriteSectorRaw(new byte[Disk.SectorSize * remaining], data.startDataSector + writing);
        }

        internal static DirectoryEntry CreateDirectory(FileSystemEntry fs)
        {
            DirectoryEntry dir = default;
            dir.attributes = 0x10u;

            // Assign both sectors the possible values. File or
            // subdirectory creations will resolve the parent.
            dir.startDirectorySector = fs.rootDirSector + 1u;
            dir.startFileSector = dir.startDirectorySector;
            return dir;
        }

        internal static DirectoryEntry CreateDirectory(ref DirectoryEntry parent, string name)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, 16, nameof(name));

            parent.numberOfDirectories++;
            parent.startFileSector = 0;

            DirectoryEntry sub = new()
            {
                attributes = 0x10u,
                startFileSector = parent.startDirectorySector + 1u
            };
            sub.startDirectorySector = sub.startFileSector;

            Span<byte> src = Encoding.ASCII.GetBytes(name);
            src.CopyTo(sub.name);
            return sub;
        }

        internal static FileEntry CreateFile(ref DirectoryEntry parent, string name)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, 16, nameof(name));

            parent.numberOfFiles++;
            parent.startDirectorySector = 0;

            FileEntry file = new() { attributes = 0x10u, startDataSector = parent.startFileSector + 1 };

            Span<byte> src = Encoding.ASCII.GetBytes(name);
            src.CopyTo(file.name);
            return file;
        }

        internal static uint GetAvailableSectorOrThrow(DiskWriter writer, uint requiredSectors)
        {
            int result = writer.GetAvailableSector((int)requiredSectors);
            if (result < 0)
            {
                throw new StorageFullException();
            }

            return (uint)result;
        }
    }

    internal ref struct FileSystemWriteInfo
    {
        internal ref FileSystemItemEntry entry;
        internal uint writingSector;
    }
}
