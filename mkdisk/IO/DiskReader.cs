using DOS.SDK.IO;
using DOS.SDK.Runtime.Structs;
using mkdisk.Exceptions;
using System;
using System.IO;

namespace mkdisk.IO
{
    // Disk Format:
    // SECTOR 0    | DiskPartitionRecord
    // SECTOR 1    | DiskPartitionEntry[:compact8]
    // SECTOR 2... | PartitionBlock
    //                  FileSystemEntry
    //                     RootDirectoryEntry
    //                     

    internal sealed class DiskReader : IDisposable
    {
        private readonly FileStream m_stream;

        internal DiskReader(string path) => m_stream = File.OpenRead(path);

        internal void ReadSectorRaw(Span<byte> buffer, uint sector)
        {
            MisalignedBufferException.ThrowIfMisaligned(buffer);

            m_stream.Seek(sector * Disk.SectorSize, SeekOrigin.Begin);
            m_stream.ReadExactly(buffer);
        }

        internal void Dispose()
        {
            m_stream.Dispose();
        }

        void IDisposable.Dispose()
        {
            this.Dispose();
        }
    }
}
