using DOS.SDK.IO;
using DOS.SDK.Runtime.Structs;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace mkdisk.IO
{
    internal readonly struct PartitionView
    {
        private readonly InlineArray2<FileSystemItemEntry> m_rootSector;
        private readonly DiskPartitionEntry m_entry;
        private readonly FileSystemEntry m_fileSystem;
        private readonly DiskStream m_reader;

        internal PartitionView(DiskStream stream, DiskPartitionEntry entry)
        {
            Span<byte> buffer = stackalloc byte[Disk.SectorSize * 1];
            stream.ReadSectorRaw(buffer, entry.startSector);

            m_fileSystem = MemoryMarshal.Read<FileSystemEntry>(buffer);

            stream.ReadSectorRaw(buffer, m_fileSystem.rootDirSector);
            m_rootSector[0] = MemoryMarshal.Read<FileSystemItemEntry>(buffer);

            m_reader = stream;
            m_entry = entry;
        }

        internal readonly bool ReadFile(string path, Span<byte> sectorAlignedBuffer)
        {
            if (path[0] != '/')
            {
                throw new ArgumentException("Invalid path format. Prefix the root with '/' when inside the partition.");
            }

            string[] entries = path.Substring(1).Split('/');

            FileSystemItemEntry parent = m_rootSector[0];
            Span<byte> temp = new byte[Disk.SectorSize];
            m_reader.ReadSectorRaw(temp, parent.startEntrySector);

            InlineArray2<FileSystemItemEntry> currentSectorEntries = MemoryMarshal.AsRef<InlineArray2<FileSystemItemEntry>>(temp);
            if (!LookupDirectory(ref currentSectorEntries, ref parent, entries, entries.Length - 1))
            {
                return false;
            }

            for (int i = 0; i < 2; i++)
            {
                FileSystemItemEntry file = currentSectorEntries[i];
                string name = Encoding.ASCII.GetString(file.name);

                if (name == entries[^1])
                {

                }
            }

            return true;
        }

        internal readonly bool ReadDirectory(string path, out FileSystemItemEntry directory)
        {
            if (string.IsNullOrEmpty(path) || path[0] != '/')
            {
                throw new ArgumentException("Invalid path format. Prefix the root with '/' when inside the partition.");
            }

            string[] entries = path.Substring(1).Split('/');
            FileSystemItemEntry parent = m_rootSector[0];

            if (entries.Length == 1 && entries[0] == string.Empty)
            {
                directory = parent;
                return true;
            }

            if (entries[^1] == string.Empty)
            {
                string[] newEntries = new string[entries.Length - 1];
                Array.Copy(entries, 0, newEntries, 0, newEntries.Length);
                entries = newEntries;
            }

            Span<byte> temp = new byte[Disk.SectorSize];
            m_reader.ReadSectorRaw(temp, parent.startEntrySector);

            InlineArray2<FileSystemItemEntry> currentSectorEntries = MemoryMarshal.AsRef<InlineArray2<FileSystemItemEntry>>(temp);
            if (!LookupDirectory(ref currentSectorEntries, ref parent, entries, entries.Length))
            {
                directory = default;
                return false;
            }

            directory = parent;
            return true;
        }

        internal readonly void Read(Span<byte> buffer, uint sector)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(sector, m_entry.startSector, nameof(sector));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(sector, m_entry.endSector, nameof(sector));
            m_reader.ReadSectorRaw(buffer, sector);
        }

        private bool LookupDirectory(
            ref InlineArray2<FileSystemItemEntry> currentSectorEntries, 
            ref FileSystemItemEntry parent,
            ReadOnlySpan<string> entries,
            int lookupLength)
        {
            for (int i = 0; i < lookupLength; i++)
            {
                for (int ii = 0; ii < 2; ii++)
                {
                    FileSystemItemEntry entry = currentSectorEntries[ii];
                    string name = Encoding.ASCII.GetString(GetRawCharsAscii(entry.name));
                    if (name == entries[i])
                    {
                        parent = currentSectorEntries[ii];
                        ReadExtent(parent, ref currentSectorEntries);
                        goto DirFound;
                    }
                }

                parent = currentSectorEntries[1];
                if (parent.extentSector == 0)
                {
                    // Part of the path is not found.
                    return false;
                }

                ReadExtent(parent, ref currentSectorEntries);

            DirFound:;
            }

            return true;
        }

        private static ReadOnlySpan<byte> GetRawCharsAscii(ReadOnlySpan<byte> asciiChars)
        {
            int index = asciiChars.IndexOf((byte)0);
            if (index < 0)
            {
                return asciiChars;
            }

            return asciiChars[..index];
        }

        private void ReadExtent(FileSystemItemEntry parent, ref InlineArray2<FileSystemItemEntry> currentSectorEntries)
        {
            Span<byte> buffer = stackalloc byte[Disk.SectorSize];
            Read(buffer, parent.startEntrySector);
            currentSectorEntries = MemoryMarshal.Read<InlineArray2<FileSystemItemEntry>>(buffer);
        }
    }
}
