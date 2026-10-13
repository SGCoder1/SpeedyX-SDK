using DOS.SDK.IO;
using DOS.SDK.Runtime.Structs;
using mkdisk.Exceptions;
using SysExtensions;
using SysExtensions.IO;
using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace mkdisk.IO
{
    internal sealed class DiskStream : IDisposable
    {
        private readonly DynamicSafeArray<DiskPartitionEntry> m_partitions;
        private readonly FileStream m_stream;
        private bool m_hardDisk;
        private bool m_bootable;
        private bool m_dirty;
        private uint m_sector;
        private DiskPartitionRecord m_record;

        internal bool IsHardDisk { get => m_hardDisk; set => m_hardDisk = value; }

        internal bool IsBootable { get => m_bootable; set => m_bootable = value; }

        internal string Path => m_stream.Name;

        internal int PartitionCount => m_partitions.Length;

        internal DiskStream(string diskPath) : this(diskPath, true)
        {
        }

        internal DiskStream(string diskPath, bool readAsExisting)
        {
            FileStream stream = File.Open(diskPath, readAsExisting ? FileMode.Open : FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
            BinaryReader reader = new(stream);

            m_stream = stream;
            m_partitions = [];
            m_partitions.LockMax(8);
            m_partitions.Preallocate(8);

            if (readAsExisting)
            {
                if (!reader.TryRead(out DiskPartitionRecord record))
                {
                    return;
                }

                if (!StructFactory.ValidateHeader(record))
                {
                    throw new InvalidOperationException("Disk image is corrupt.");
                }

                reader.Seek(Disk.SectorSize * record.partitionStartSector);

                InlineArray8<DiskPartitionEntry> entries = reader.Read<InlineArray8<DiskPartitionEntry>>();
                for (int i = 0; i < record.partitionCount; i++)
                {
                    m_partitions.Add(entries[i]);
                }

                m_record = record;
                m_bootable = record.status == 0x80;
                m_hardDisk = record.magic == MemoryMarshal.AsRef<byte>("SGHD"u8);
            }
        }

        internal PartitionEditor CreatePartition(uint sizeInKB)
        {
            m_record.partitionCount++;
            if (m_record.partitionStartSector == 0)
            {
                m_record.partitionStartSector = 1;
            }

            uint endSector = m_sector + ((sizeInKB * 1024u) / Disk.SectorSize);

            DiskPartitionEntry entry = default;
            entry.startSector = m_sector;
            entry.endSector = endSector;
            entry.flags = m_partitions.Length == 0 && m_bootable ? 0x40u : 0x10u;

            m_dirty = true;
            m_partitions.Add(entry);
            m_sector = endSector + 1u;
            return new(this, entry);
        }

        internal void Flush()
        {
            WriteSectorRaw(MemoryConversions.AsBytes(in m_record), 0);

            InlineArray8<DiskPartitionEntry> inlineEntries = default;
            for (int i = 0; i < m_partitions.Length; i++)
            {
                inlineEntries[i] = m_partitions[i];
            }

            WriteSectorRaw(MemoryConversions.AsBytes(in inlineEntries), m_record.partitionStartSector);
            m_dirty = false;
        }

        internal void Dispose()
        {
            if (m_dirty)
            {
                Flush();
            }

            m_stream.Dispose();
        }

        internal void SetLength(int lengthInMB)
        {
            m_stream.SetLength(lengthInMB * 1024 * 1024);
        }

        internal PartitionEditor EditPartition(int index) => new(this, m_partitions[index]);

        internal PartitionView ViewPartition(int index) => new(this, m_partitions[index]);

        internal int GetAvailableSector(int requiredSectors)
        {
            const int searchSectors = 8;
            const int searchByteSize = Disk.SectorSize * searchSectors;

            if (requiredSectors == 0)
            {
                return -1;
            }

            int read;
            int allocatingSectors = 0;
            int sectorIndex = 2;  // sectors 0 and 1 are always used
            Span<byte> sectorBuffer = new byte[searchByteSize];

            using TemporaryPositionStream tmp0 = new(m_stream);
            m_stream.Seek(Disk.SectorSize * sectorIndex, SeekOrigin.Begin);

            while ((read = m_stream.Read(sectorBuffer)) != 0)
            {
                int searchingSectors = read / Disk.SectorSize;
                for (int i = 0; i < searchingSectors; i++)
                {
                    if (!sectorBuffer.Slice(i * Disk.SectorSize, Disk.SectorSize).ContainsAnyExcept((byte)0))
                    {
                        allocatingSectors++;
                        if (allocatingSectors == requiredSectors)
                        {
                            return sectorIndex;
                        }

                        continue;
                    }

                    sectorIndex++;
                    allocatingSectors = 0;
                }
            }

            // Avoid dealing with misaligned sectors at the end. 
            // The data is malformed anyway.
            return -1;
        }

        internal void Initialize()
        {
            m_sector = 2;
            m_dirty = true;
            m_record = StructFactory.GetDiskHeader(m_hardDisk ? DiskType.HDD : DiskType.ISO, m_bootable);
        }

        internal void ReadSectorRaw(Span<byte> buffer, uint sector)
        {
            MisalignedBufferException.ThrowIfMisaligned(buffer);

            m_stream.Seek(sector * Disk.SectorSize, SeekOrigin.Begin);
            m_stream.ReadExactly(buffer);
        }

        internal void WriteSectorRaw(ReadOnlySpan<byte> buffer, uint sector)
        {
            m_stream.Seek(sector * Disk.SectorSize, SeekOrigin.Begin);
            m_stream.Write(buffer);
        }

        void IDisposable.Dispose() => this.Dispose();
    }
}
