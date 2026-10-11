using DOS.SDK.IO;
using DOS.SDK.Runtime.Structs;
using SysExtensions;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace mkdisk.IO
{
    internal readonly struct PartitionView
    {
        private readonly InlineArray2<FileSystemItemEntry> m_rootSector;
        private readonly DiskPartitionEntry m_entry;
        private readonly FileSystemEntry m_fileSystem;
        private readonly DiskWriter m_writer;

        internal PartitionView(DiskWriter writer, DiskPartitionEntry entry)
        {
            FileSystemEntry fse = Partitioner.GetFileSystem(entry);
            FileSystemItemEntry root = Partitioner.CreateRootDirectory(fse);

            m_writer = writer;
            m_entry = entry;
            m_fileSystem = fse;
            m_rootSector[0] = root;

            Write(MemoryConversions.AsBytes(in fse), entry.startSector);
            Write(MemoryConversions.AsBytes(in root), fse.rootDirSector);
        }

        internal readonly void CreateFile(string path) => CreateFile(path, null);

        internal readonly void CreateFile(string path, ReadOnlySpan<byte> sectorAlignedBuffer)
        {
            if (path[0] != '/')
            {
                throw new ArgumentException("Invalid path format. Prefix the root with '/' when inside the partition.");
            }

            path = path.Substring(1);
            string[] entries = path.Split('/');

            // There's going to be a lot of overwrites...
            // Well, every sector has 2 FSIEs. Pretty nice for contigious space.
            FileSystemItemEntry parent = m_rootSector[0];
            uint lastSectorWrite = parent.startEntrySector;

            Span<byte> temp = new byte[Disk.SectorSize];
            m_writer.ReadSectorRaw(temp, parent.startEntrySector);

            InlineArray2<FileSystemItemEntry> currentSectorEntries = MemoryMarshal.AsRef<InlineArray2<FileSystemItemEntry>>(temp);
            for (int i = 0; i < entries.Length - 1; i++)
            {
                FileSystemItemEntry current = Partitioner.CreateDirectory(ref parent, entries[i]);
                this.AddToEntries(ref lastSectorWrite, ref currentSectorEntries, ref parent, current);
            }

            FileSystemItemEntry file = Partitioner.CreateFile(ref parent, entries[^1]);
            this.AddToEntries(ref lastSectorWrite, ref currentSectorEntries, ref parent, file);
                
            Write(MemoryConversions.AsBytes(in currentSectorEntries), lastSectorWrite);    
            lastSectorWrite = parent.startEntrySector;

            if (!sectorAlignedBuffer.IsEmpty)
            {
                FileSystemWriteInfo info = new() { writingSector = parent.startEntrySector, entry = ref file };
                Partitioner.EditFile(m_writer, ref info, sectorAlignedBuffer);
            }
        }

        internal readonly void Write(ReadOnlySpan<byte> buffer, uint sector)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(sector, m_entry.startSector, nameof(sector));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(sector, m_entry.endSector, nameof(sector));
            m_writer.WriteSectorRaw(buffer, sector);
        }

        private void AddToEntries(
            ref uint lastSectorWrite,
            ref InlineArray2<FileSystemItemEntry> currentSectorEntries, 
            ref FileSystemItemEntry parent, 
            FileSystemItemEntry current)
        {
            for (int _i = 0; _i < 2; _i++)
            {
                ref FileSystemItemEntry entryToWrite = ref currentSectorEntries[_i];
                if (entryToWrite.Equals(default))
                {
                    entryToWrite = current;
                    parent = current;
                    break;
                }

                if (_i == 1)
                {
                    uint extent = Partitioner.GetAvailableSectorOrThrow(m_writer, 1);
                    if (extent == entryToWrite.startEntrySector)
                    {
                        extent++;
                    }

                    entryToWrite.extentSector = extent;
                    Write(MemoryConversions.AsBytes(in currentSectorEntries), lastSectorWrite);

                    currentSectorEntries = default;
                    lastSectorWrite = extent;
                    break;
                }
            }
        }
    }
}
