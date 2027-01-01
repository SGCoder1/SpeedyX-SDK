using DOS.SDK.Build;
using DOS.SDK.Build.Binary.Builders;
using DOS.SDK.Build.Binary.Generators;
using DOS.SDK.Build.BuildResources;
using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Syntax.Intermediate;
using sgcc.Properties;
using System;
using System.CommandLine;
using System.IO;

namespace sgcc
{
    internal partial class Program
    {
        private static void Main(string[] args)
        {
            Option<bool> a32compat = new("--compat-32bit", "-c32") { Description = BR.CLI.Dsc_32BitCompat };
            Option<bool> noFrmPtr = new("--no-frame-ptr", "-nofrm") { Description = BR.CLI.Dsc_NoFramePtr };
            Option<bool> asmDump = new("-d", "--dump-assembly") { Description = BR.CLI.Dsc_Intermediate };
            Option<bool> preProcess = new("--pre-process", "-pr") { Description = BR.CLI.Dsc_PreProc };
            Option<bool> asProject = new("--project", "-p") { Description = BR.CLI.Dsc_Project };
            Option<string> outputPath = new("--output", "-o") { Description = BR.CLI.Dsc_OutFile };
            Option<OptimizationLevel> optLevel = new("--optimization", "-op") { Description = BR.CLI.Dsc_Optimization };
            Option<TargetArchitecture> targetArch = new("--arch", "-a") { Description = BR.CLI.Dsc_Arch, };
            Option<AssemblyType> asmType = new("-t", "--type") { Description = string.Format(BR.CLI.Dsc_AsmType, "compiler"), Required = true };
            Option<string[]> refPaths = new("-r", "--references") { Description = BR.CLI.Dsc_RefLibs, Arity = ArgumentArity.OneOrMore };
            Argument<string[]> sourcePath = new("paths") { Description = BR.CLI.Dsc_SrcFile };

            Console.Title = $"SGCode Compiler ({AssemblyInfo.Version})";

            RootCommand root = [a32compat, noFrmPtr, asProject, outputPath, optLevel, asmType, asmDump, preProcess, targetArch, refPaths, sourcePath];
            root.SetAction((result) =>
            {
                BuildOptions options = new(
                    result.GetValue(asmType),
                    result.GetValue(sourcePath),
                    result.GetValue(outputPath),
                    result.GetValue(asProject),
                    result.GetValue(preProcess),
                    result.GetValue(asmDump),
                    result.GetValue(noFrmPtr),
                    result.GetValue(optLevel),
                    result.GetValue(targetArch),
                    result.GetValue(refPaths));

                if (options.SourcePaths.Length == 0)
                {
                    BuildConsole.WriteError("No source files were given.");
                    return;
                }

                if (options.IsProjectManifiest && !File.Exists(options.SourcePaths[0]))
                {
                    BuildConsole.WriteError("Project file does not exist.");
                    return;
                }

                __true_main(options);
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

        private static void __true_main(BuildOptions options)
        {
            CompilerParser parser = new(options);
            if (!parser.Parse(out var problems))
            {
                BuildConsole.WriteProblems(problems, true);
                return;
            }

            using (var manager = parser.OpenTypeManager())
            using (var reader = parser.OpenCacheReader())
            {
                IRTree tree = IRTree.CreateFrom(parser.Tree);
                if (reader.HasErrors)
                {
                    BuildConsole.WriteProblems(reader.Problems, true);
                    return;
                }

                if (options.Architecture == TargetArchitecture.spdx16 ||
                    options.Architecture == TargetArchitecture.spdx32)
                {
                    SGAssemblyVirtualRegisterAllocator allocator = new(tree.RawValues, options);
                    allocator.Devirtualize();
                }

                AssemblyGenerator generator = AssemblyGenerator.CreateGenerator(options, tree.RawValues);
                generator.AssemblyName = "bin-sgc";
                if (!generator.Generate())
                {
                    BuildConsole.WriteError("A fatal error occurred when generating instructions.");
                    return;
                }

                if (options.GenerateIntermediateSources)
                {
                    generator.WriteIntermediateCode();
                    generator.WriteIntermediateDump();
                }

                using BinaryBuilder builder = generator.CreateBuilder();
                if (!builder.Build())
                {
                    BuildConsole.WriteProblems(reader.Problems, true);
                    return;
                }
            }

            BuildConsole.WriteSuccess("Compilation success!");
        }
    }
}
