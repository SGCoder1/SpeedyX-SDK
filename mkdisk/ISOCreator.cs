using DOS.SDK.Runtime.Structs;
using mkdisk.IO;
using System;
using System.IO;

namespace mkdisk
{
    internal class ISOCreator
    {
        internal static void Create(string fileName, int sizeInMB, string[] files)
        {
            if (sizeInMB > 1024)
                throw new Exception("Cannot create a disk with over 1 GB of space.");

            // Convert size from MB to bytes
            int sizeInBytes = sizeInMB * 1024 * 1024;

            using FileStream fs = File.Create(fileName + ".img");
            fs.SetLength(sizeInBytes);

            DiskPartitionRecord record = StructFactory.GetDiskHeader(DiskType.ISO, true);
            record.partitionStartSector = 2;
            record.partitionCount = 1;

            DiskPartitionEntry entry = Partitioner.GetBootablePartition();
            FileSystemEntry fsentry = Partitioner.GetFileSystem(entry);

            // root folder (S:/)
            DirectoryEntry root = Partitioner.CreateDirectory(fsentry);

            // boot folder (S:/boot/)
            DirectoryEntry exec = Partitioner.CreateDirectory(ref root, "boot");

            // flat executable file (S:/boot/exc16.bin)
            FileEntry file = Partitioner.CreateFile(ref exec, "exc16.bin");
            file.dataSectorCount = 1;

            // The entire ISO is hardcoded.
            fs.WriteToSector(StructFactory.ToArray(record), 0, 1);                             // writeAt: 0
            fs.WriteToSector(StructFactory.ToArray(entry), record.partitionStartSector, 1);    // writeAt: 2
            fs.WriteToSector(StructFactory.ToArray(fsentry), entry.startSector, 1);            // writeAt: 3
            fs.WriteToSector(StructFactory.ToArray(root), fsentry.rootDirSector, 1);
            fs.WriteToSector(StructFactory.ToArray(exec), root.startDirectorySector, 1);
            fs.WriteToSector(StructFactory.ToArray(file), exec.startFileSector, 1);
            fs.WriteToSector(File.ReadAllBytes(files[0]), file.startDataSector, 1);

            Console.WriteLine($"Disc image created successfully at {fileName}.img");
        }
    }
}
