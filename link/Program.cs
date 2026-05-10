using DOS.SDK.Build;
using DOS.SDK.Build.Binary.Builders;
using DOS.SDK.Build.Binary.Generators;
using System.CommandLine;
using System.CommandLine.Parsing;

namespace link
{
    internal class Program
    {
        static void Main(string[] args)
        {
            Option<AssemblyType> type = new("--asmType", "-t")
            {
                Description = "The type of binary file the linker will output.",
                Required = true,
                CustomParser = (r) => {
                    Token token = r.Tokens[0];
                    if (!Enum.TryParse(token.Value, out AssemblyType t))
                    {
                        r.AddError("Invalid assembly type.");
                        return default;
                    }

                    if (t == AssemblyType.obj)
                    {
                        r.AddError("Cannot output an object file.");
                        return default;
                    }

                    return t;
                }
            };

            Argument<string> path = new("filePath")
            {
                Description = "The file path to an object file or the directory path to multiple object files.",
                Arity = ArgumentArity.ExactlyOne
            };

            Option<string> output = new("--output", "-o")
            {
                Description = "Specifies the output path of the binary file.",
                Arity = ArgumentArity.ZeroOrOne
            };

            RootCommand root = [type, path, output];
            root.SetAction(r => {
                AssemblyType t = r.GetValue(type);
                string p = r.GetValue(path)!;
                string o = r.GetValue(output)!;

                BuildOptions options = new(t, p, !string.IsNullOrEmpty(o), o, false, false, OptimizationLevel.None);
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
            });

            ParseResult result = root.Parse(args);
            result.Invoke(new() { EnableDefaultExceptionHandler = false });
        }
    }
}
