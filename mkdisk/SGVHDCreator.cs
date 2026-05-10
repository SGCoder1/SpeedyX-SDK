using DOS.SDK.Runtime.Structs;
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace mkdisk
{
    public class SGVHDCreator
    {
        private const string DEFAULT_EXTENSION = ".svd";

        public static void Create(string filePath, int sizeInMB)
        {
            if (sizeInMB > 1024)
                throw new Exception("Cannot create a disk with over 1 GB of space.");

            // Convert size from MB to bytes
            int sizeInBytes = sizeInMB * 1024 * 1024;

            // Create the file
            using (FileStream fs = File.Create(filePath + DEFAULT_EXTENSION, sizeInBytes))
            {
                // Write the header

                DiskPartitionRecord record = StructFactory.GetDiskHeader(DiskType.HDD, false);
                fs.Write(new byte[sizeInBytes]);
                fs.Seek(0, SeekOrigin.Begin);
                fs.Write(StructFactory.ToArray(record), 0, Marshal.SizeOf<DiskPartitionRecord>());
            }

            Console.WriteLine($"VHD created successfully at {filePath}{DEFAULT_EXTENSION}");
        }
    }
}
