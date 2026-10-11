using DOS.SDK.IO;
using DOS.SDK.Runtime;
using DOS.SDK.Runtime.Structs;
using mkdisk.IO;
using SysExtensions;
using System;
using System.IO;
using Console = System.Console;
using DOSPtr = DOS.SDK.System.DOSPtr;

namespace mkdisk
{
    partial class DiskUseActionFactory
    {
        static void __impl_create(ArgumentOptions context)
        {
            if (context.diskSize <= 0)
            {
                ColorizedConsole.WriteLine("Cannot have a negative or empty disk size.", ConsoleColor.Red);
                return;
            }

            if (context.asBootable && context.partitionSize <= 0)
            {
                ColorizedConsole.WriteLine("Cannot have a negative or empty size for a bootable partition.", ConsoleColor.Red);
                return;
            }

            using DiskWriter writer = new(context.diskPath, context.diskSize, context.asHardDiskDrive, context.asBootable);
            writer.Initialize();

            PartitionView view = writer.CreatePartition((uint)context.partitionSize);
            string workingDirectory = Path.GetDirectoryName(context.importPath);
            if (workingDirectory.Length == 0)
            {
                workingDirectory = context.importPath;
            }

            string[] files = Directory.GetFiles(workingDirectory, "*",
                new EnumerationOptions() { AttributesToSkip = FileAttributes.ReparsePoint, RecurseSubdirectories = true });

            for (int i = 0; i < files.Length; i++)
            {
                string translated = Partitioner.TranslatePath(files[i], workingDirectory);

                Span<byte> buffer = new byte[Disk.SectorSize * 4];
                using FileStream s0 = File.OpenRead(files[i]);
                _ = s0.Read(buffer);

                view.CreateFile(translated, buffer);
            }
        }

        static void __impl_list(ArgumentOptions context)
        {
            if (string.IsNullOrEmpty(context.virtualPath))
            {
                ColorizedConsole.WriteLine("A virtual path in the disk must be specified.", ConsoleColor.Red);
                return;
            }

            try
            {
                using Emulator emu = GetTempEmulator(context.diskPath);
                FileSystemItemEntry e = VirtualPathReader.GetDirectory(context.virtualPath, out int partition, out DOSPtr pReusableSector);
                VirtualPathInfo[] paths = VirtualPathReader.ListDirectories(e, partition, pReusableSector);
                WriteFormattedDirectoryTree(context.virtualPath, paths);
            }
            catch (Exception ex)
            {
                ColorizedConsole.WriteLine("[exception] " + ex.Message, ConsoleColor.Red);
            }

            return;
        }

        static void __impl_init(ArgumentOptions context)
        {
            if (!context.shouldForceYes)
            {
                if (!WriteConfirmationWarning("Initializing the disk will cause all data to be wiped."))
                {
                    ColorizedConsole.WriteLine("Aborted.", ConsoleColor.White);
                    return;
                }
            }

            using Emulator emu = GetTempEmulator(context.diskPath);
            emu.Disk.Initialize();
            return;
        }

        static void __impl_format(ArgumentOptions context)
        {
            using Emulator emu = GetTempEmulator(context.diskPath);

            ReadOnlySpan<Partition> partitions = emu.Disk.Partitions;
            if (!Checks.CheckFormattable(partitions) ||
                !Checks.CheckPartitionAccess(partitions, context.partitionIndex))
            {
                return;
            }

            if (!context.shouldForceYes)
            {
                if (!WriteConfirmationWarning("Formatting the partition will cause its data to be wiped."))
                {
                    ColorizedConsole.WriteLine("Aborted.", ConsoleColor.White);
                    return;
                }
            }

            emu.Disk.Format(context.partitionIndex);
            return;
        }

        private static Emulator GetTempEmulator(string diskPath) => new(new DefaultEmulatorGraphicsCanvas(), 4, diskPath);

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

        private static void WriteFormattedDirectoryTree(string directoryPath, VirtualPathInfo[] pathsWithin)
        {
            Console.WriteLine($"Directory tree of {directoryPath}:");
            Console.WriteLine();
            if (pathsWithin.Length == 0)
            {
                Console.WriteLine("[empty]");
                return;
            }

            for (int i = 0; i < pathsWithin.Length; i++)
            {
                VirtualPathInfo info = pathsWithin[i];
                ConsoleColor color = info.folder ? ConsoleColor.Blue : ConsoleColor.White;

                ColorizedConsole.WriteLine(string.Concat("   ", info.name, info.folder ? "/" : ""), color);
            }
        }
    }
}
