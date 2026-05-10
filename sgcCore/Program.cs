using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binary.Builders;
using DOS.SDK.Build.Binary.Generators;
using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Syntax.IR;
using SysExtensions;
using System;
using System.Threading.Tasks.Sources;

namespace sgcc
{
    internal partial class Program
    {
        private static void Main(string[] args)
        {
            Console.Title = "SGCode Compiler (0.0.1)"; ;

            if (args.Length < 1)
            {
                Console.WriteLine("sgcc.exe [option] [fileName]\n");
                Console.WriteLine("option:\n");
                Console.WriteLine("-p, --project: Tells the compiler to take the source file as a project maifiest.");
                Console.WriteLine("-pr, --preProcess: Outputs the preprocessed code SGCode.");
                Console.WriteLine("-o, --output: Specifies the path where the output should be written.");
                Console.WriteLine("-op, --optimization: Specifies the optimization level of .");
                Console.WriteLine("-a, --showAsm: Outputs a intermediate assembly code.");
                Console.WriteLine("-t, --type: Set the assembly type the compiler will output.");
                Console.WriteLine("   Available types:");
                Console.WriteLine("     - Library");
                Console.WriteLine("     - Executable");
                return;
            }

            OptimizationLevel optimization = OptimizationLevel.None;
            int optimzationIndex = args.IndexOfAny("-op", "--optimization");
            int assemblyIndex = args.IndexOfAny("-a", "--showAsm");
            int outputTypeIndex = args.IndexOfAny("-t", "--type");
            int outputFileIndex = args.IndexOfAny("-o", "--output");
            int preProcessIndex = args.IndexOfAny("-pr", "--preProcess");
            // int projInfoIndex = args.IndexOfAny("-pr", "--project");
            string srcPath = args[^1];

            if (outputTypeIndex < 0)
            {
                BuildConsole.WriteError("Output type must be specified.");
                return;
            }

            if (!Enum.TryParse(args[outputTypeIndex + 1], out AssemblyType result))
            {
                BuildConsole.WriteError("Output type specified was invalid.");
                return;
            }

            if (optimzationIndex >= 0)
            {
                if (!Enum.TryParse(args[optimzationIndex + 1], out optimization))
                {
                    BuildConsole.WriteError("Optimization level specified was invalid.");
                    return;
                }
            }

            BuildOptions options = new(
                result, 
                srcPath, 
                outputFileIndex >= 0, 
                args[outputFileIndex + 1], 
                preProcessIndex >= 0, 
                assemblyIndex >= 0,
                optimization);
            
            CompilerParser parser = new(options);
            if (!parser.Parse(out var problems))
            {
                BuildConsole.WriteProblems(problems);
                return;
            }

            using (var reader = parser.OpenCacheReader())
            using (var manager = parser.OpenTypeManager())
            {
                IRTree tree = IRTree.CreateFrom(parser.Tree);
                if (reader.HasErrors)
                {
                    BuildConsole.WriteProblems(reader.Problems);
                    return;
                }

                AssemblyGenerator generator = AssemblyGenerator.CreateGenerator(options, tree);
                generator.AssemblyName = "bin-sgc";
                if (!generator.Generate())
                {
                    BuildConsole.WriteError("A fatal error occurred when generating instructions.");
                    return;
                }

                if (options.GenerateIRSourceCode)
                {
                    generator.WriteIntermediateDump();
                }

                BinaryBuilder builder = generator.CreateBuilder();
                builder.Build();
            }

            BuildConsole.WriteSuccess("Compilation success!");
        }
    }
}
