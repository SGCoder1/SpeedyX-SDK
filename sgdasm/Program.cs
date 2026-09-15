using DOS.SDK.Runtime.Processor;
using DOS.SDK.Runtime.Structs;
using SysExtensions;
using SysExtensions.IO;
using System.CommandLine;
using System.CommandLine.Parsing;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Console = System.Console;

namespace sgdasm;

internal static partial class Program
{
    private static void Main(string[] args)
    {
        Option<bool> flatBin = new("--flat", "-f")
        {
            Arity = ArgumentArity.Zero,
            Description = "Specifies that the binary specified is a flat executable"
        };

        Option<int> baseCode = new("--code", "-c")
        {
            HelpName = "rva",
            Description = "Specifies the RVA for the .text section, requires flat binary to be specified",
            CustomParser = argp_offs_spec
        };

        Option<int> baseCodeOff = new("--codeOffset", "-co")
        {
            HelpName = "offset",
            Description = "Specifies the file offset for the .text section, requires flat binary to be specified",
            CustomParser = argp_offs_spec
        };

        Option<int> baseData = new("--data", "-d")
        {
            HelpName = "rva",
            Description = "Specifies the RVA for the .data section, requires flat binary to be specified",
            CustomParser = argp_offs_spec
        };

        Option<int> baseDataOff = new("--dataOffset", "-do")
        {
            HelpName = "offset",
            Description = "Specifies the file offset for the .data section, requires flat binary to be specified",
            CustomParser = argp_offs_spec
        };

        Argument<string> fileArg = new("filePath")
        {
            Description = "The path to the binary file",
            CustomParser = (a) =>
                {
                    if (a.Tokens.Count == 0)
                    {
                        a.AddError("File path must be specified.");
                        return default;
                    }

                    Token t = a.Tokens[0];

                    string? fileName = t.Value;
                    if (!File.Exists(fileName))
                    {
                        a.AddError("Specified file does not exist.");
                        return default;
                    }

                    return fileName;
                }
        };

        RootCommand r = [fileArg, flatBin, baseCode, baseData, baseCodeOff, baseDataOff];
        r.SetAction(p =>
        {
            bool isFlat = p.GetValue(flatBin);
            string path = p.GetValue(fileArg)!;

            DisassemblyInfo info = default;
            info.path = path;
            info.flat = isFlat;
            if (isFlat)
            {
                info.flatCodeAddr = p.GetValue(baseCode);
                info.flatDataAddr = p.GetValue(baseData);
                info.flatCodeOffset = p.GetValue(baseCodeOff);
                info.flatDataOffset = p.GetValue(baseDataOff);
            }

            Disassemble(info);
        });

        r.Validators.Add(r =>
        {
            bool flat = r.GetValue(flatBin);

            if (flat)
            {
                int code = r.GetValue(baseCodeOff);
                int data = r.GetValue(baseDataOff);

                if (code != 0 && data == 0)
                {
                    r.AddError("You must specify the data section offset");
                }
            }
        });

        ParseResult result = r.Parse(args);
        result.Invoke(new InvocationConfiguration() { EnableDefaultExceptionHandler = false });
    }

    internal static void Disassemble(DisassemblyInfo info)
    {
        SGSymbolHeader symbolHeader;
        DisassemblyState state = default;
        state.info = info;
        state.relocations = [];
        state.symbols = [];

        var loader = DisassemblyHandlers.GetLoader(info.flat);
        state.header = loader(info, ref state);

        if (state.codeBytes == null || state.dataBytes == null)
        {
            // The error has already been written.
            // We don't need to do any more.
            return;
        }

        state.symbolPath = Path.ChangeExtension(info.path, ".sgsymb");
        state.symbolFound = File.Exists(state.symbolPath);

        if (state.symbolFound)
        {
            // Get the reader and buffer everything here.

            using BinaryReader symbolReader = new(File.OpenRead(state.symbolPath), Encoding.ASCII);
            symbolHeader = StructFactory.ToStruct<SGSymbolHeader>(symbolReader.ReadBytes(32));

            if (!StructFactory.ValidateHeader(symbolHeader))
            {
                Console.WriteLine($"Error: The symbol being loaded is invalid.");
                return;
            }

            if (symbolHeader.bin_uid != state.header.bin_uid)
            {
                Console.WriteLine($"Error: The symbol file does not match with binary.");
                return;
            }

            symbolReader.Seek(symbolHeader.entryOffset, SeekOrigin.Begin);
            for (int i = 0; i < symbolHeader.entryCount; i++)
            {
                Debug.Assert(symbolReader != null, "Symbol reader should not be null.");

                int size = Marshal.SizeOf<SGSymbolEntry>();

                SGSymbolEntry entry = StructFactory.ToStruct<SGSymbolEntry>(symbolReader.ReadBytes(size));
                long pos = symbolReader.GetPosition();
                symbolReader.Seek(entry.nameOffset);

                string str = symbolReader.ReadString(DisassemblyHandlers.StrLen(symbolReader));
                symbolReader.Seek(pos);

                state.symbols.Add(entry, str);
            }
        }

        using AssemblyReader reader = new(state.codeBytes, state.dataBytes);
        using StreamWriter sw = new(File.Create($"{Path.GetFileNameWithoutExtension(info.path)}-dasm.asm"));
        Dictionary<DataEntry, string> dataItems = [];

        sw.WriteMetadata(ref state);
        sw.WriteLine();
        sw.WriteLine(".SECTION .DATA:");
        while (!reader.EndOfData)
        {
            DataEntry entry = reader.ReadData();

            if (entry is StringDataEntry s)
            {
                sw.Write('\t');
                sw.WriteLine($"str_{state.stringEntries:X4} db {s.Data.Enclose('"')}");
                dataItems.Add(entry, $"str_{state.stringEntries:x4}");
                state.stringEntries++;
            }

            if (entry is IntDataEntry i)
            {
                sw.Write('\t');
                sw.WriteLine($"num_{state.intEntries:X4} db {i.Data}");
                dataItems.Add(entry, $"num_{state.intEntries:x4}");
                state.intEntries++;
            }
        }

        sw.WriteLine();
        sw.WriteLine(".SECTION .TEXT:");
        while (!reader.EndOfCode)
        {
            int binPos = reader.CodePosition + (info.flat ? info.flatCodeAddr : state.header.code.rva);
            if (state.symbols.TryGetKey(k => k.rva == binPos, out SGSymbolEntry entry))
            {
                sw.WriteLine();
                sw.Write(state.symbols[entry]);
                sw.WriteLine(":");
            }

            Instruction inst;

            try
            {
                inst = reader.ReadCode();
            }
            catch
            {
                sw.Write($"0x{binPos:x4}: {reader.LastInstruction.ToHexString(true)}");
                sw.Write(new string(' ', 4));
                sw.WriteLine("<failed to decode instruction: invalid binary, exception>");
                continue;
            }

            OperandMode mode = inst.TryGetOperandMode();

            byte mne = reader.LastInstruction[0];
            byte fnl = reader.LastInstruction[3];
            byte[] arg = inst.Arguments;
            int actualLen = arg.Length;
            int argLen = actualLen - (mode >= OperandMode.dispL ? 1 : 0);

            sw.Write($"0x{binPos:x4}: {reader.LastInstruction.ToHexString(true)}");
            sw.Write(new string(' ', 4));

            if (inst == Instruction.Invalid)
            {
                sw.WriteLine("<failed to decode instruction: invalid binary>");
                continue;
            }

            sw.Write('\t');
            sw.Write(inst.Name.ToLower());

            if (inst is JumpInstruction)
            {
                short target = Unsafe.ReadUnaligned<short>(ref arg[0]);
                bool unresolved = target == 0;

                if (mode == OperandMode.pcrel)
                {
                    target = (short)((binPos + 4) + target);
                }

                sw.Write(' ');
                sw.Write(mode == OperandMode.mem16L ? $"[0x{target:x4}]" : $"0x{target:x4}");

                if (state.symbols.TryGetKey(k => k.rva == target, out entry) && !unresolved)
                {
                    sw.WriteLine($"   <{state.symbols[entry]}>");
                    continue;
                }

                for (int i = 0; i < state.relocations.Count; i++)
                {
                    int codePos = reader.CodePosition - 4;
                    AsmRelocation r = state.relocations.Keys.ElementAt(i);
                    if (r.replaceOffset > codePos &&
                        r.replaceOffset < codePos + 4)
                    {
                        sw.Write($"   <reloc {state.relocations[r]}>");
                        break;
                    }
                }

                if (target >= state.header.data.rva)
                {
                    int dtPos = StructFactory.BASE_DATA;
                    DataEntry r = DataEntry.Empty;

                    for (int i = 0; i < dataItems.Count; i++)
                    {
                        r = dataItems.Keys.ElementAt(i);

                        if (dtPos == target)
                            break;

                        if (r is IntDataEntry)
                            dtPos += 2;
                    }

                    if (dataItems.TryGetValue(r, out var name))
                        sw.Write($"   <{name}>");
                }

                sw.WriteLine();
                continue;
            }

            IInstructionFormat format = Instruction.Format(MemoryMarshal.AsRef<uint>(reader.LastInstruction));

            Debug.Assert(format != null);
            if (inst is SingleOpcodeInstruction)
            {
                sw.Write(' ');
                switch (format)
                {
                    case NormalInstructionFormat n:
                        sw.WriteLine(n.dst.ToLowerString());
                        continue;
                }
            }

            if (inst is DualOpcodeInstruction)
            {
                sw.Write(' ');
                switch (format)
                {
                    case NormalInstructionFormat n:
                        sw.WriteLine($"{n.dst.ToLowerString()}, {n.src.ToLowerString()}");
                        continue;

                    case DisplacementInstructionFormat d:
                        {
                            sbyte offset = (sbyte)d.offset;
                            char c = offset < 0 ? '-' : '+';

                            switch (mode)
                            {
                                case OperandMode.dispL:
                                    {
                                        sw.Write('[');
                                        if (d.baseReg != 0)
                                        {
                                            sw.Write($"{d.baseReg.ToLowerString()} {c} ");
                                        }

                                        sw.Write($"0x{d.offset:x2}");
                                        sw.Write("], ");

                                        sw.WriteLine(d.dst.ToLowerString());
                                        continue;
                                    }

                                case OperandMode.dispR:
                                    {
                                        sw.Write(d.dst.ToLowerString());
                                        sw.Write(", ");

                                        if (d.baseReg == 0)
                                        {
                                            sw.WriteLine($"[0x{d.offset:x2}]");
                                            continue;
                                        }

                                        if (d.offset == 0)
                                        {
                                            sw.WriteLine($"[{d.baseReg.ToLowerString()}]");
                                            continue;
                                        }

                                        sw.WriteLine($"[{d.baseReg.ToLowerString()} {c} 0x{d.offset:x2}]");
                                        continue;
                                    }

                                default:
                                    sw.WriteLine("<failed to decode instruction: invalid operand mode>");
                                    continue;
                            }
                        }

                    case ImmediateInstructionFormat i:
                        if (mode == OperandMode.mem16R)
                        {
                            sw.WriteLine($"{i.dst.ToLowerString()}, [0x{i.imm:x4}]");
                            continue;
                        }

                        sw.WriteLine($"{i.dst.ToLowerString()}, 0x{i.imm:x4}");
                        continue;

                    default:
                        sw.WriteLine("<failed to decode instruction: invalid binary>");
                        continue;
                }
            }

            sw.WriteLine();
        }
    }
}

internal struct DisassemblyInfo
{
    internal string path;
    internal bool flat;

    internal int flatCodeAddr;
    internal int flatCodeSize;
    internal int flatCodeOffset;

    internal int flatDataAddr;
    internal int flatDataSize;
    internal int flatDataOffset;
}

internal struct DisassemblyState
{
    internal SGVMHeader header;
    internal DisassemblyInfo info;
    internal Dictionary<SGSymbolEntry, string> symbols;
    internal Dictionary<AsmRelocation, string> relocations;
    internal int stringEntries;
    internal int intEntries;
    internal bool symbolFound;
    internal string symbolPath;
    internal byte[] codeBytes;
    internal byte[] dataBytes;
}
