using DOS.SDK.Runtime.Structs;
using SysExtensions;
using System;

namespace mkdisk.IO
{
    internal readonly struct PartitionView
    {
        private readonly FileSystemItemEntry m_root;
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
            m_root = root;

            Write(fse.AsBytes(), entry.startSector);
        }

        internal readonly void CreateFile(string path) => CreateFile(path, null);

        internal readonly void CreateFile(string path, ReadOnlySpan<byte> sectorAlignedBuffer)
        {
            if (path[0] != '/')
            {
                throw new ArgumentException("Invalid path format. Prefix the root with '/' when inside the partition.");
            }

            path = path.Substring(1);

            uint lastSectorWrite;
            string[] entries = path.Split('/');
            FileSystemEntry fs = m_fileSystem;
            FileSystemItemEntry parent = m_root;

            // There's going to be a lot of overwrites...
            Write(m_root.AsBytes(), fs.rootDirSector);
            lastSectorWrite = fs.rootDirSector;

            for (int i = 0; i < entries.Length - 1; i++)
            {
                FileSystemItemEntry current = Partitioner.CreateDirectory(ref parent, entries[i]);
                Write(parent.AsBytes(), lastSectorWrite);
                Write(current.AsBytes(), parent.startEntrySector);
                lastSectorWrite = parent.startEntrySector;
            }

            FileSystemItemEntry file = Partitioner.CreateFile(ref parent, entries[^1]);
            Write(parent.AsBytes(), lastSectorWrite);
            Write(file.AsBytes(), parent.startEntrySector);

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
    }
}
