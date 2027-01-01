using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binary.Builders;
using DOS.SDK.Build.Binary.Generators;
using DOS.SDK.Build.BuildResources;
using DOS.SDK.Build.Syntax.Intermediate;
using System.CommandLine;
using System.CommandLine.Help;
using System.IO;

namespace ilcmp
{
    internal class Program
    {
        private static int Main(string[] args)
        {
            HelpOption help = new();
            Option<bool> asmDump = new("-d", "--dump-assembly") { Description = BR.CLI.Dsc_Intermediate };
            Option<string> outputPath = new("--output", "-o") { Description = BR.CLI.Dsc_OutFile };
            Option<OptimizationLevel> optLevel = new("--optimization", "-op") { Description = BR.CLI.Dsc_Optimization };
            Option<TargetArchitecture> targetArch = new("--arch", "-a") { Description = string.Format(BR.CLI.Dsc_Arch, "transpiler"), };
            Option<AssemblyType> asmType = new("-t", "--type") { Description = string.Format(BR.CLI.Dsc_AsmType, "transpiler") };
            Argument<string> sourcePath = new("path") { Arity = ArgumentArity.ExactlyOne };


            Command command = new(RootCommand.ExecutableName) { asmDump, outputPath, optLevel, targetArch, asmType, new VersionOption(), sourcePath };
#if DEBUG
            command.Add(help);
#endif

            command.SetAction((result) =>
            {
                AssemblyType type = result.GetValue(asmType);
                if (type == 0)
                {
#if DEBUG
                    (help.Action as HelpAction)!.Invoke(result);
#endif
                    return (int)ProgramResult.MISSING_ARG;
                }

                BuildOptions options = new(
                    type,
                    result.GetValue(sourcePath)!,
                    result.GetValue(outputPath)!,
                    false,
                    false,
                    result.GetValue(asmDump),
                    result.GetValue(optLevel),
                    result.GetValue(targetArch),
                    ["corlib-clr.ref.sglib", "bios.ref.sglib"]);

                __true_main(options);
                return (int)ProgramResult.OK;
            });

            ParseResult result = command.Parse(args);
            return result.Invoke(new()
            {
                EnableDefaultExceptionHandler =
#if DEBUG
                false
#else
                true
#endif
            });
        }

        private static int __true_main(BuildOptions options)
        {
            if (!File.Exists(options.SourcePaths[0]))
            {
                return (int)ProgramResult.FILE_NOT_FOUND;
            }

            ManagedLibraryParser_AOT parser = new(options, true);
            if (!parser.Parse(out var problems))
            {
                BuildConsole.WriteProblems(problems, false);
                return (int)ProgramResult.PARSE_FAIL;
            }

            using (TypeCacheManager manager = new())
            using (CacheReader reader = parser.OpenCacheReader())
            {
                if (options.Architecture == TargetArchitecture.spdx16 ||
                    options.Architecture == TargetArchitecture.spdx32)
                {
                    SGAssemblyVirtualRegisterAllocator allocator = new(parser.IRTree, options);
                    allocator.Devirtualize();
                }

                AssemblyGenerator generator = AssemblyGenerator.CreateGenerator(options, parser.IRTree);
                generator.AssemblyName = "sgc-clr";
                if (!generator.Generate())
                {
                    BuildConsole.WriteError("A fatal error occurred when generating instructions.");
                    return (int)ProgramResult.BUILD_FAIL;
                }

                if (options.GenerateIntermediateSources)
                {
                    generator.WriteIntermediateCode();
                    generator.WriteIntermediateDump();
                }

                using BinaryBuilder builder = generator.CreateBuilder();
                if (!builder.Build())
                {
                    return (int)ProgramResult.BUILD_FAIL;
                }
            }

            return (int)ProgramResult.OK;
        }
    }

    internal enum ProgramResult
    {
        OK,
        MISSING_ARG = 0x01,
        BUILD_FAIL = 0x02,
        PARSE_FAIL = 0x04,
        FILE_NOT_FOUND = 0x10,
    }
}
