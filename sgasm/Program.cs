using DOS.SDK.Build;
using DOS.SDK.Build.Binary.Builders;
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
            Option<AssemblyType> outputType = new("--output-type", "-t") { Description = string.Format(BR.CLI.Dsc_AsmType, "assembler"), Required = true };
            Option<string> outputPath = new("--output", "-o") { Description = BR.CLI.Dsc_OutFile };
            Argument<string[]> sourcePath = new("paths") { Description = BR.CLI.Dsc_SrcFile };

            Console.Title = $"SG Assembler ({AssemblyInfo.Version})";

            RootCommand root = [outputType, outputPath, sourcePath];
            root.SetAction((result) => {
                var oRes = result.GetResult(outputType);
                for (int i = 0; i < oRes.Tokens.Count; i++)
                {
                    if (oRes.Tokens[i].Value == "--outputType")
                    {
                        BuildConsole.WriteWarn("--outputType: Argument is deprecated. Use --output-type instead.");
                    }
                }

                __true_main(result.GetValue(outputType), result.GetValue(outputPath), result.GetValue(sourcePath)); });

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

        private static void __true_main(AssemblyType type, string outputPath, string[] sourcePath)
        {
            BuildOptions options = new(type, sourcePath, outputPath, false, false, false, 0);
            AssemblerParser parser = new(options);
            if (!parser.Parse(out var problems))
            {
                BuildConsole.WriteProblems(problems, true);
                return;
            }

            BinaryBuilder builder = parser.CreateBuilder();
            builder.Build();

            BuildConsole.WriteSuccess($"Assembly success!");
        }
    }
}
