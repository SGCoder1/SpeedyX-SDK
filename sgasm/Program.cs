using DOS.SDK.Build;
using DOS.SDK.Build.Binary.Builders;
using DOS.SDK.Build.Binary.Generators;
using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Syntax.Emit;
using System;
using System.Collections.Generic;
using System.Linq;

namespace sgasm
{
    internal class Program
    {
        static void Main(string[] args)
        {
            AssemblyType outT = 0;
            int outTypeArgsIndex = args.IndexOf("-ot", "--outputType");
            int outFileArgsIndex = args.IndexOf("-o", "--output");
            string sourcePath = args[^1];

            if (args.Length < 2 || args.Contains("-help"))
            {
                Console.WriteLine("Arguments too small!\n");
                WriteHelpMessage();
                return;
            }

            if (outTypeArgsIndex < 0)
            {
                Console.WriteLine("Cannot assemble without a specified output type.");
                Console.WriteLine("Type 'sgasm -help' for more information.");
                return;
            }

            if (outTypeArgsIndex >= 0)
            {
                TryParseArgToOption(args[outTypeArgsIndex + 1], ref outT);
            }

            AssemblerParser parser;

            if (outFileArgsIndex >= 0)
                parser = new(new(outT, sourcePath, outFileArgsIndex >= 0, args[outFileArgsIndex + 1], false, false, OptimizationLevel.None));
            else
                parser = new(new(outT, sourcePath, false));

            if (!parser.Parse(out IReadOnlyCollection<Problem> roList))
            {
                BuildConsole.WriteProblems(roList);
                return;
            }

            parser.AssemblyName = "bin-asm";

            BinaryBuilder builder = parser.CreateBuilder();
            builder.Build();

            BuildConsole.WriteSuccess($"Assembly success!");
        }

        private static void WriteHelpMessage()
        {
            Console.WriteLine("Syntax: sgasm [option] *.[asm | sobj]\n");
            Console.WriteLine("[Options]\n==========");
            Console.WriteLine("-ot | --outputType        The type of file that the assembler it will output. Allowable ");
            Console.WriteLine("                          options include: ");
            Console.WriteLine("                           - lib (Library file | .dll)");
            Console.WriteLine("                           - flat (Flat executable | .bin)");
            Console.WriteLine("                           - exe (Executable file | .sgexe)");
            Console.WriteLine();
            Console.WriteLine("-o | --output             The file that the assembler will use as the output.");
            Console.WriteLine("This assembler does not assemble files that are not under the .asm extension!");
        }

        private static void TryParseArgToOption(string output, ref AssemblyType outT)
        {
            try
            {
                outT = Enum.Parse<AssemblyType>(output);
            }
            catch (Exception ex)
            {
                BuildConsole.WriteError(ex.Message);
                WriteHelpMessage();
                Environment.Exit(0x00A1);
            }
        }
    }
}
