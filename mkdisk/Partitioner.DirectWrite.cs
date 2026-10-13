using DOS.SDK.IO;
using DOS.SDK.Runtime.Structs;
using mkdisk.IO;
using SysExtensions;
using System;

namespace mkdisk
{
    partial class Partitioner
    {
        private static void CreateNewFileInternal(DiskStream stream, ref FileSystemWriteInfo info, ReadOnlySpan<byte> sectorAlignedBuffer)
        {
            uint sectorLength = (uint)(sectorAlignedBuffer.Length / Disk.SectorSize);
            uint dataEntrySector = GetAvailableSectorOrThrow(stream, 1u);
            info.entry.startEntrySector = dataEntrySector;
            info.entry.entrySectorCount = 1u;

            FileDataEntry data = new() { dataSectorCount = sectorLength };
            stream.WriteSectorRaw(MemoryConversions.AsBytes(in data), dataEntrySector);

            uint rawDataSector = GetAvailableSectorOrThrow(stream, sectorLength);

            data.full = 1;
            data.startDataSector = rawDataSector;
            stream.WriteSectorRaw(MemoryConversions.AsBytes(in data), dataEntrySector);
            stream.WriteSectorRaw(sectorAlignedBuffer, rawDataSector);
            stream.WriteSectorRaw(MemoryConversions.AsBytes(in info.entry), info.writingSector);
        }

        private static void CreateNewExtentInternal(DiskStream stream, ref FileSystemWriteInfo info, FileDataEntry data, ReadOnlySpan<byte> sectorAlignedBuffer)
        {
            uint sectorLength = (uint)(sectorAlignedBuffer.Length / Disk.SectorSize);
            uint remaining = sectorLength - data.dataSectorCount;
            uint writing = sectorLength - remaining;

            data.full = 1;
            stream.WriteSectorRaw(MemoryConversions.AsBytes(in data), info.entry.startEntrySector);
            stream.WriteSectorRaw(sectorAlignedBuffer.Slice(0, (int)(writing * Disk.SectorSize)), data.startDataSector);

            if (data.extentSector == 0)
            {
                data.extentSector = GetAvailableSectorOrThrow(stream, 1);
            }

            FileDataEntry extentData = new() { dataSectorCount = remaining };
            stream.WriteSectorRaw(MemoryConversions.AsBytes(in extentData), data.extentSector);

            extentData.startDataSector = GetAvailableSectorOrThrow(stream, remaining);
            stream.WriteSectorRaw(sectorAlignedBuffer.Slice((int)(writing * Disk.SectorSize)), extentData.startDataSector);
        }
    }
}
