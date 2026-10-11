using DOS.SDK.IO;
using DOS.SDK.Runtime.Structs;
using mkdisk.Exceptions;
using SysExtensions;
using SysExtensions.IO;
using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace mkdisk.IO
{
    internal class DiskWriter : IDisposable
    {
        private readonly DynamicSafeArray<DiskPartitionEntry> m_partitions;
        private readonly FileStream m_stream;
        private readonly bool m_hardDisk;
        private readonly bool m_bootable;
        private bool m_dirty;
        private uint m_sector;
        private DiskPartitionRecord m_record;

        internal string Path => m_stream.Name;

        internal int PartitionCount => m_partitions.Length;

        internal DiskWriter(string diskOutputPath, long sizeInMB, bool isHardDrive, bool isBootable)
        {
            m_partitions = [];
            m_partitions.Preallocate(8);
            m_partitions.LockMax(8);

            m_bootable = isBootable;
            m_hardDisk = isHardDrive;
            m_stream = File.Open(diskOutputPath, FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
            m_stream.SetLength(sizeInMB * 1024 * 1024);
        }

        internal PartitionView CreatePartition(uint sizeInKB)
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

        internal PartitionView GetPartition(int index) => new(this, m_partitions[index]);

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
