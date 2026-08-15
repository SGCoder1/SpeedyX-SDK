using DOS.SDK.Build;
using DOS.SDK.Build.Binary.Builders;
using DOS.SDK.Build.Binary.Generators;
using DOS.SDK.Build.BuildResources;
using DOS.SDK.Build.Parsing;
using sgasm.Properties;
using System;
using System.CommandLine;

namespace sgasm
{
    internal class Program
    {
        static void Main(string[] args)
        {
            Option<AssemblyType> outputType = new("--outputType", "-t") { Description = string.Format(BR.CLI.Dsc_AsmType, "assembler"), Required = true };
            Option<string> outputPath = new("--output", "-o") { Description = BR.CLI.Dsc_OutFile };
            Argument<string> sourcePath = new("path") { Description = BR.CLI.Dsc_SrcFile };

            Console.Title = $"SG Assembler ({AssemblyInfo.Version})";

            RootCommand root = [outputType, outputPath, sourcePath];
            root.SetAction((result) => __true_main(result.GetValue(outputType), result.GetValue(outputPath), result.GetValue(sourcePath)));

            ParseResult result = root.Parse(args);
            result.Invoke(new()
            {
                EnableDefaultExceptionHandler =
#if DEBUG
                false,
#else
                true
#endif
            });
        }

        private static void __true_main(AssemblyType type, string outputPath, string sourcePath)
        {
            BuildOptions options = new(type, sourcePath, outputPath, false, false, OptimizationLevel.None);
            AssemblerParser parser = new(options);
            if (!parser.Parse(out var problems))
            {
                BuildConsole.WriteProblems(problems);
                return;
            }

            BinaryBuilder builder = parser.CreateBuilder();
            builder.Build();

            BuildConsole.WriteSuccess($"Assembly success!");
        }
    }
}
