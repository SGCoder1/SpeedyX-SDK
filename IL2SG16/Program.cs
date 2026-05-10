using DOS.SDK.Build;
using DOS.SDK.Build.Binary.Builders;
using DOS.SDK.Build.Binary.Sections;
using DOS.SDK.Build.Syntax.IR;
using Mono.Cecil;
using Mono.Cecil.Cil;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;

namespace IL2SG16
{
    internal class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length != 3)
            {
#if DEBUG
                Console.WriteLine("Usage: IL2SG16.exe --output <name> <managedLibPath>");
#endif
                return (int)ProgramResult.OK;
            }

            string outputFilePath = args[1];
            string managedLibPath = args[2];

            if (!File.Exists(managedLibPath))
            {
                return (int)ProgramResult.FILE_NOT_FOUND;
            }

            ManagedLibraryParser parser = new(new(AssemblyType.obj, managedLibPath, false));
            if (!parser.Parse(out var probs))
            {
                BuildConsole.WriteProblems(probs);
                return (int)ProgramResult.PARSE_FAIL;
            }

            parser.AssemblyName = Path.GetFileNameWithoutExtension(managedLibPath) + "_sg16";
            DefaultBinaryBuilder builder = parser.CreateBuilder();
            builder.Build();
            return (int)ProgramResult.OK;
        }
    }

    internal enum ProgramResult
    {
        OK,
        PARSE_FAIL = 0x04,
        FILE_NOT_FOUND = 0x10,
    }
}
