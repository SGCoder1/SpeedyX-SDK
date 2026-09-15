using DOS.SDK.IO;
using System;
using System.IO;

namespace mkdisk.IO
{
    internal static class DiskWriterExtensions
    {
        internal static void ReadSector(this FileStream fs, Span<byte> buffer, int sector, int sectorCount)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(sector, nameof(sector));
            ArgumentOutOfRangeException.ThrowIfNegative(sectorCount, nameof(sectorCount));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(buffer.Length, sectorCount * Disk.SectorSize, nameof(sectorCount));

            if (buffer.Length % Disk.SectorSize != 0)
                throw new Exception("Buffer length must be a multiple of the disk sector size. Use new T[n * Disk.SectorSize].");

            fs.Position = sector * Disk.SectorSize;
            fs.ReadExactly(buffer);
        }

        internal static void ReadSector(this FileStream fs, Span<byte> buffer, uint sector, uint sectorCount)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)buffer.Length, sectorCount * Disk.SectorSize, nameof(sectorCount));

            fs.Position = sector * Disk.SectorSize;
            fs.ReadExactly(buffer);
        }

        internal static void WriteToSector(this FileStream fs, ReadOnlySpan<byte> buffer, int sector, int sectorCount)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(sector, nameof(sector));
            ArgumentOutOfRangeException.ThrowIfNegative(sectorCount, nameof(sectorCount));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(buffer.Length, sectorCount * Disk.SectorSize, nameof(sectorCount));

            fs.Position = sector * Disk.SectorSize;
            fs.Write(buffer);
        }

        internal static void WriteToSector(this FileStream fs, ReadOnlySpan<byte> buffer, uint sector, uint sectorCount)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)buffer.Length, sectorCount * Disk.SectorSize, nameof(sectorCount));

            fs.Position = sector * Disk.SectorSize;
            fs.Write(buffer);
        }
    }
}
