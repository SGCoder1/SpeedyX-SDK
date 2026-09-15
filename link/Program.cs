using DOS.SDK.Build;
using DOS.SDK.Build.Binary.Builders;
using DOS.SDK.Build.Binary.Generators;
using DOS.SDK.Build.BuildResources;
using link.Properties;
using System.CommandLine;

namespace link
{
    internal class Program
    {
        static void Main(string[] args)
        {
            Option<AssemblyType> type = new("--asmType", "-t") { Description = string.Format(BR.CLI.Dsc_AsmType, "linker"), Required = true };
            Option<string> output = new("--output", "-o") { Description = BR.CLI.Dsc_OutFile, Arity = ArgumentArity.ExactlyOne };
            Argument<string> path = new("filePath") { Description = BR.CLI.Dsc_SrcObjs, Arity = ArgumentArity.ExactlyOne };

            Console.Title = $"SpeedyX Linker ({AssemblyInfo.Version})";

            RootCommand root = [type, path, output];
            root.SetAction(r =>
            {
                return __true_main(r.GetValue(type), r.GetValue(path)!, r.GetValue(output));
            });

            ParseResult result = root.Parse(args);
            result.Invoke(new()
            {
                EnableDefaultExceptionHandler =
#if DEBUG
                false
#else
                true
#endif
            });
        }

        private static int __true_main(AssemblyType type, string path, string? output)
        {
            if (type == AssemblyType.obj)
            {
                BuildConsole.WriteError("Cannot output an object file.");
                return 1;
            }

            BuildOptions options = new(type, path, output, false, false, 0);
            ObjectLinkerParser parser = new(options);
            if (!parser.Parse(out var problems))
            {
                foreach (var problem in problems)
                {
                    BuildConsole.WriteError(problem.Message);
                }

                return 1;
            }

            BinaryBuilder builder = parser.CreateBuilder();
            builder.Build();
            return 0;
        }
    }
}
