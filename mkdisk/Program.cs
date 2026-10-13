using mkdisk.Properties;
using SysExtensions;
using System;
using System.CommandLine;

using Console = System.Console;

namespace mkdisk
{
    internal class Program
    {
        private static void Main(string[] args)
        {
            // TODO: Add file editing to 'mkdisk'.

            // CLI FORMAT: 'mkdisk [options] [diskPath]'

            Option<DiskUseAction> mode = new("--mode", "-m") { Description = "The action the utility should do." };
            Option<string> virtPath = new("--virtual-path", "-vp") { Description = "The fully qualified virtual path that specifies a file or folder." };
            Option<bool> hdd = new("--hard-disk-drive", "-hdd") { Description = "Specifies whether to output a hard disk drive. Ommiting this outputs a CD image." };
            Option<bool> force = new("--force-yes", "-y") { Description = "Specifies whether to automatically say 'yes' on warnings." };
            Option<bool> boot = new("--bootable", "-b") { Description = "Specifies whether the image should be bootable."};
            Option<string> importFolder = new("--import-directory", "-d") { Description = "The directory on your filesystem to import its files." };
            Option<int> partSize = new("--partition-size", "-ps") { Description = "Sets the partition size in kilobytes (KB)." };
            Option<int> diskSize = new("--disk-size", "-ds") { Description = "Sets the disk size in megabytes (MB)." };
            Option<int> partIdx = new("--partition-index", "-pi") { Description = "Sets which partition (0-based) to operate on." };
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
    }
}
