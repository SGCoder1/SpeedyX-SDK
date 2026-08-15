using mkdisk.Properties;
using SysExtensions;
using System;
using System.IO;

namespace mkdisk
{
    internal class Program
    {
        private static void Main(string[] args)
        {
            Console.Title = $"Disk Creation Utility ({AssemblyInfo.Version})";

            if (args.Length < 4)
            {
                Console.WriteLine("Arguments too short!");
                WriteHelp();
                return;
            }

            int hardDiskArgIdx = args.IndexOfAny("--hardDisk", "-hdd");
            int diskSizeArgIdx = args.IndexOfAny("--diskSize", "-ds");
            int directoryArgIdx = args.IndexOfAny("--directory", "-d");
            int diskImageArgIdx = args.IndexOfAny("--diskImage", "-img");

            if (hardDiskArgIdx >= 0 && directoryArgIdx >= 0)
            {
                ColorizedConsole.WriteLine("Cannot specify directory when using the hard disk option.", ConsoleColor.Red);
                return;
            }

            if (diskSizeArgIdx < 0)
            {
                ColorizedConsole.WriteLine("Disk size MUST be specified.", ConsoleColor.Red);
                return;
            }

            if (!int.TryParse(args[diskSizeArgIdx + 1], out int size))
            {
                ColorizedConsole.WriteLine("Could not parse the specified size.", ConsoleColor.Red);
                return;
            }

            if (size <= 0)
            {
                ColorizedConsole.WriteLine("Cannot have a negative or empty disk size.", ConsoleColor.Red);
                return;
            }

            if (hardDiskArgIdx >= 0)
            {
                string hddArg = args[hardDiskArgIdx + 1];

                Console.WriteLine($"Creating hard disk {hddArg}\n");
                SGVHDCreator.Create(hddArg, size);
                return;
            }

            if (diskImageArgIdx >= 0)
            {
                if (directoryArgIdx < 0)
                {
                    Console.WriteLine("Directory for the entries must be specified.");
                    return;
                }

                string imageArg = args[diskImageArgIdx + 1];
                string dirArg = args[directoryArgIdx + 1];

                Console.WriteLine($"Creating disk image {args[1]}\n");
                ISOCreator.Create(imageArg, size, Directory.GetFiles(dirArg));
            }

            Console.WriteLine("Press any key to continue...");
            Console.ReadKey(true);
        }

        private static void WriteHelp()
        {
            Console.WriteLine("Usage: mkdisk.exe [options] [fileName]");
            Console.WriteLine();
            Console.WriteLine("Options:");
            Console.WriteLine("-hd, --hardDisk   -- Sets the disk format to output a hard disk.");
            Console.WriteLine("-ds, --disksize   -- Sets the disk size in megabytes (MB).");
            Console.WriteLine("-d, --directory   -- Sets the folder to be archived into the hard disk.");
            Console.WriteLine("-i, --diskImage   -- Sets the disk format to output a disc image.");
        }
    }
}
