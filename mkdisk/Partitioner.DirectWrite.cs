using DOS.SDK.IO;
using DOS.SDK.Runtime.Structs;
using mkdisk.IO;
using SysExtensions;
using System;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace mkdisk
{
    partial class Partitioner
    {
        private static void CreateNewFileInternal(DiskWriter writer, ref FileSystemWriteInfo info, ReadOnlySpan<byte> sectorAlignedBuffer)
        {
            uint sectorLength = (uint)(sectorAlignedBuffer.Length / Disk.SectorSize);
            uint dataEntrySector = GetAvailableSectorOrThrow(writer, 1u);
            info.entry.startEntrySector = dataEntrySector;
            info.entry.entrySectorCount = 1u;

            FileDataEntry data = new() { dataSectorCount = sectorLength };
            writer.WriteSectorRaw(MemoryConversions.AsBytes(in data), dataEntrySector);

            uint rawDataSector = GetAvailableSectorOrThrow(writer, sectorLength);

            data.full = 1;
            data.startDataSector = rawDataSector;
            writer.WriteSectorRaw(MemoryConversions.AsBytes(in data), dataEntrySector);
            writer.WriteSectorRaw(sectorAlignedBuffer, rawDataSector);
            writer.WriteSectorRaw(MemoryConversions.AsBytes(in info.entry), info.writingSector);
        }

        private static void CreateNewExtentInternal(DiskWriter writer, ref FileSystemWriteInfo info, FileDataEntry data, ReadOnlySpan<byte> sectorAlignedBuffer)
        {
            uint sectorLength = (uint)(sectorAlignedBuffer.Length / Disk.SectorSize);
            uint remaining = sectorLength - data.dataSectorCount;
            uint writing = sectorLength - remaining;

            data.full = 1;
            writer.WriteSectorRaw(MemoryConversions.AsBytes(in data), info.entry.startEntrySector);
            writer.WriteSectorRaw(sectorAlignedBuffer.Slice(0, (int)(writing * Disk.SectorSize)), data.startDataSector);

            if (data.extentSector == 0)
            {
                data.extentSector = GetAvailableSectorOrThrow(writer, 1);
            }

            FileDataEntry extentData = new() { dataSectorCount = remaining };
            writer.WriteSectorRaw(MemoryConversions.AsBytes(in extentData), data.extentSector);

            extentData.startDataSector = GetAvailableSectorOrThrow(writer, remaining);
            writer.WriteSectorRaw(sectorAlignedBuffer.Slice((int)(writing * Disk.SectorSize)), extentData.startDataSector);
        }
    }
}
