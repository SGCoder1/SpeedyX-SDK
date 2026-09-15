using DOS.SDK.IO;
using DOS.SDK.Runtime;
using DOS.SDK.Runtime.Structs;
using mkdisk.Properties;
using SysExtensions;
using System;
using System.CommandLine;
using System.IO;

using Console = System.Console;

namespace mkdisk
{
    internal class Program
    {
        private static void Main(string[] args)
        {
            // TODO: Add file editing to 'mkdisk'.

            // CLI FORMAT: 'mkdisk [options] [diskPath]'

            Option<DiskUseAction> mode = new("--mode", "-m");
            Option<string> virtPath = new("--virtual-path", "-vp");
            Option<bool> hdd = new("--hard-disk-drive", "-hdd");
            Option<bool> force = new("--force-yes", "-y");
            Option<bool> boot = new("--bootable", "-b");
            Option<string> importFolder = new("--import-directory", "-d") { Description = "The directory on your filesystem to import its files." };
            Option<int> partSize = new("--partition-size", "-ps") { Description = "Sets the partition size in kilobytes (KB)." };
            Option<int> diskSize = new("--disk-size", "-ds") { Description = "Sets the disk size in megabytes (MB)." };
            Option<int> partIdx = new("--partition-ondex", "-pi");
            Argument<string> path = new("path") { Arity = ArgumentArity.ExactlyOne };

            Console.Title = $"SGVM Disk Creation Utility ({AssemblyInfo.Version})";

            RootCommand root = [mode, virtPath, hdd, force, boot, importFolder, partSize, diskSize, partIdx, path];
            root.SetAction((result) =>
            {
                DiskUseAction action = result.GetValue(mode);
                ArgumentOptions options = new()
                {
                    action = action.IsDefault() ? DiskUseAction.create : action,
                    importPath = result.GetValue(importFolder),
                    partitionIndex = result.GetValue(partIdx),
                    partitionSize = result.GetValue(partSize),
                    virtualPath = result.GetValue(virtPath),
                    shouldForceYes = result.GetValue(force),
                    asHardDiskDrive = result.GetValue(hdd),
                    diskSize = result.GetValue(diskSize),
                    asBootable = result.GetValue(boot),
                    diskPath = result.GetValue(path)
                };

                __true_main(options);
            });

            ParseResult result = root.Parse(args);

#if DEBUG
            result.Invoke(new() { EnableDefaultExceptionHandler = true });
#else
            result.Invoke();
#endif
            return;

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
                ColorizedConsole.WriteLine("Disk size must be specified.", ConsoleColor.Red);
                return;
            }

            if (!int.TryParse(args[diskSizeArgIdx + 1], out int actualSize))
            {
                ColorizedConsole.WriteLine("Could not parse the specified size.", ConsoleColor.Red);
                return;
            }

            if (actualSize <= 0)
            {
                ColorizedConsole.WriteLine("Cannot have a negative or empty disk size.", ConsoleColor.Red);
                return;
            }

            if (hardDiskArgIdx >= 0)
            {
                string hddArg = args[hardDiskArgIdx + 1];

                Console.WriteLine($"Creating hard disk {hddArg}\n");
                SGVHDCreator.Create(hddArg, actualSize);
                return;
            }

            if (diskImageArgIdx >= 0)
            {
                if (directoryArgIdx < 0)
                {
                    Console.WriteLine("Directory for the entries must be specified.");
                    return;
                }

                return;

                string imageArg = args[diskImageArgIdx + 1];
                string dirArg = args[directoryArgIdx + 1];

                Console.WriteLine($"Creating disk image {args[1]}\n");
                ISOCreator.Create(imageArg, actualSize, Directory.GetFiles(dirArg));
            }

            Console.WriteLine("Press any key to continue...");
            Console.ReadKey(true);
        }

        private static void __true_main(ArgumentOptions result)
        {
            if (string.IsNullOrEmpty(result.diskPath))
            {
                ColorizedConsole.WriteLine("Path to the disk must be specified.", ConsoleColor.Red);
                return;
            }

            DiskUseActionHandler handler = DiskUseActionFactory.Create(result.action);
            handler(result);
        }

        private static bool WriteConfirmationWarning(string warningMessage)
        {
            ColorizedConsole.WriteLine(warningMessage, ConsoleColor.Yellow);

        loop:
            Console.Write("Do you want to continue? (y/N) ");

            string s = Console.ReadLine();
            if (string.IsNullOrEmpty(s))
            {
                return false;
            }

            switch (s[0])
            {
                case 'N':
                case 'n':
                    return false;
                case 'Y':
                case 'y':
                    return true;
            }

            Console.WriteLine("Please answer the question.");
            Console.WriteLine();
            goto loop;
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
