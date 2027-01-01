using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binary.Builders;
using DOS.SDK.Build.Binary.Sections;
using DOS.SDK.Build.BuildResources;
using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Emit;
using DOS.SDK.Runtime.Processor;
using DOS.SDK.Runtime.Structs;
using SysExtensions;
using SysExtensions.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using HeaderInfo = (string name, DOS.SDK.Runtime.Structs.SGVMHeader header);

namespace link
{
    internal class ObjectLinkerParser : BuildParser
    {
        private static readonly int SymbolEntrySize = Marshal.SizeOf<SGSymbolEntry>();
        private static readonly int RelocEntrySize = Marshal.SizeOf<AsmRelocation>();

        private byte[] m_code;
        private byte[] m_data;

        internal override string ExtensionSearch => "*.sobj";

        internal ObjectLinkerParser(BuildOptions options) : base(options)
        {
            m_code = [];
            m_data = [];
        }

        internal override bool Parse(out ReadOnlySpan<Problem> problems)
        {
            if (!BuildConsole.WriteBuildMessage(options, outputPath, out string[] paths))
            {
                problems = new Problem[] { new(sourcePath, ProblemKind.Error, BR.CLI.Err_SourceMissing, null!) };
                return false;
            }

            bool flat = options.OutputType == AssemblyType.flat;
            byte[][] dataBlocks = new byte[paths.Length][];
            byte[][] codeBlocks = new byte[paths.Length][];
            HeaderInfo[] headers = new HeaderInfo[paths.Length];
            BinaryReader[] readers = new BinaryReader[paths.Length];
            List<SGAssemblyLabel>[] symbObjs = new List<SGAssemblyLabel>[paths.Length];
            List<SGAssemblyLabel>[] exprObjs = new List<SGAssemblyLabel>[paths.Length];
            List<SGAssemblyLabel>[] imprObjs = new List<SGAssemblyLabel>[paths.Length];

            for (int i = 0; i < paths.Length; i++)
            {
                string path = paths[i];
                ref BinaryReader reader = ref readers[i];

                reader = new(File.OpenRead(path));

                byte[] bytes = reader.ReadBytes(Marshal.SizeOf<SGVMHeader>());
                headers[i] = (path, MemoryMarshal.Read<SGVMHeader>(bytes));

                symbObjs[i] = [];
                exprObjs[i] = [];
                imprObjs[i] = [];
            }

            DynamicSafeArray<Problem> list = [];

            // Verify if ALL of them are object files
            for (int i = 0; i < headers.Length; i++)
            {
                (string path, SGVMHeader header) = headers[i];
                if (!StructFactory.ValidateHeader(header))
                {
                    list.Add(new Problem(path, ProblemKind.Error, $"The file {path} has an invalid header.", null!));
                    continue;
                }

                AssemblyType type = (AssemblyType)header.artifactType;
                switch (type)
                {
                    case AssemblyType.obj:
                        break;

                    default:
                        list.Add(new Problem(path, ProblemKind.Error, $"The file {path} is not an object file.", null!));
                        continue;
                }

                BinaryReader reader = readers[i];

                reader.Seek(header.code.offset);
                codeBlocks[i] = reader.ReadBytes((int)header.code.size);

                reader.Seek(header.data.offset);
                dataBlocks[i] = reader.ReadBytes((int)header.data.size);
            }

            if (list.Find(m => m.Kind == ProblemKind.Error) != null)
            {
                problems = list;
                return false;
            }

            for (int i = 0; i < headers.Length; i++)
            {
                SGVMHeader header = headers[i].header;
                BinaryReader reader = readers[i];

                ExtractSymbols(reader, header.symbols, codeBlocks, i, symbObjs[i]);
                ExtractSymbols(reader, header.exports, codeBlocks, i, exprObjs[i]);
                ExtractSymbols(reader, header.imports, codeBlocks, i, imprObjs[i]);

                ExtractRelocations(reader, header.rlCode, symbObjs[i]);
                ExtractRelocations(reader, header.rlCode, imprObjs[i]);

                symbols.AddRange(symbObjs[i]);
                exports.AddRange(exprObjs[i]);
                imports.AddRange(imprObjs[i]);
            }

            for (int i = 0; i < readers.Length; i++)
            {
                readers[i].Dispose();
            }

            MergeBlock(ref m_code, codeBlocks);
            MergeBlock(ref m_data, dataBlocks);

            List<SGAssemblyLabel> importsToRemove = [];
            for (int i = 0; i < imports.Count; i++)
            {
                SGAssemblyLabel import = imports[i];
                SGAssemblyLabel? l = symbols.FirstOrDefault(m => m.Name == import.Name);
                if (l != null)
                {
                    for (int j = 0; j < import.RelocationOffsets.Length; j++)
                    {
                        l.ResolveRelocation(import.RelocationOffsets[j], import.RelocationModes[j]);
                    }

                    importsToRemove.Add(imports[i]);
                }
            }

            for (int i = 0; i < importsToRemove.Count; i++) // too dynamic to do in 1 loop
            {
                imports.Remove(importsToRemove[i]);
            }

            if (ContainsUnresolvedReferences(out var tmp))
            {
                problems = tmp;
                return false;
            }

            for (int i = 0; i < symbObjs.Length; i++)
            {
                SGVMHeader header = headers[i].header;
                uint codeBase = CalculateCodeBaseOffset(codeBlocks, i);
                SGAssemblyLabel[] objs = [.. symbObjs[i]];

                for (int j = 0; j < objs.Length; j++)
                {
                    SGAssemblyLabel label = objs[j];

                    uint[] o = label.RelocationOffsets;
                    OperandMode[] m = label.RelocationModes;

                    for (int k = 0; k < o.Length; k++)
                    {
                        uint v = o[k]; // interesting
                        if (v == 0)
                            continue;

                        short addr = (short)label.Address;
                        if (m[k] == OperandMode.pcrel)
                        {
                            uint rem = v % 4;
                            uint rvaBase = header.code.rva;
                            if (flat)
                            {
                                rvaBase = codeBase;
                                addr -= 0x1000;
                            }

                            // finalize before calculating offset
                            addr += (short)codeBase;

                            addr = (short)(addr - (rvaBase + v + (4 - rem))); // to avoid corrupting instruction(s)
                        }

                        nuint instructionRef = CalculateInstructionOffset(codeBlocks, v);
                        InstructionEncoder.EncodeImmediate(ref Unsafe.As<byte, uint>(ref m_code[instructionRef]), (ushort)addr);
                    }
                }
            }

            problems = [];
            return true;
        }

        internal override BinaryBuilder CreateBuilder() => new LinkedBinaryBuilder(options.OutputType, outputPath, m_code, m_data, symbols, exports, imports, rstr);

        // ------------------
        // Private Methods
        // ------------------
        private bool ContainsUnresolvedReferences(out DynamicSafeArray<Problem> problems)
        {
            problems = [];
            bool result = false;

            for (int i = 0; i < symbols.Count; i++)
            {
                var symbol = symbols[i];
                if (!symbol.Resolved)
                {
                    result = true;
                    problems.Add(new Problem(string.Empty, ProblemKind.Error, $"Unresolved reference: {symbol.Name} [{MethodMangler.Demangle(symbol.Name, false)}]", null!));
                }
            }

            for (int i = 0; i < imports.Count; i++)
            {
                var symbol = imports[i];
                if (!symbol.Resolved)
                {
                    result = true;
                    problems.Add(new Problem(string.Empty, ProblemKind.Error, $"Unresolved import: {symbol.Name} [{MethodMangler.Demangle(symbol.Name, false)}]", null!));
                }
            }

            for (int i = 0; i < exports.Count; i++)
            {
                var symbol = exports[i];
                if (!symbol.Resolved)
                {
                    result = true;
                    problems.Add(new Problem(string.Empty, ProblemKind.Error, $"Unresolved export: {symbol.Name} [{MethodMangler.Demangle(symbol.Name, false)}]", null!));
                }
            }

            return result;
        }


        private static uint CalculateCodeBaseOffset(byte[][] array, int index)
        {
            ArgumentNullException.ThrowIfNull(array, nameof(array));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(index, array.Length, nameof(index));

            uint result = 0;
            for (int i = 0; i < array.Length; i++)
            {
                if (i == index)
                    break;

                result += (uint)array[i].Length;
            }

            return result;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint CalculateInstructionOffset(uint rawOffset) => rawOffset - (rawOffset % 4);

        private static uint CalculateInstructionOffset(byte[][] codeByteArrays, uint relocOffset)
        {
            ArgumentNullException.ThrowIfNull(codeByteArrays, nameof(codeByteArrays));
            ArgumentOutOfRangeException.ThrowIfEqual(codeByteArrays.Length, 0);

            uint cumlativeBase = 0;
            uint alignedOffset = CalculateInstructionOffset(relocOffset);

            // instruction must be inside a block:
            //      - under the bounds of a block

            for (int i = 0; i < codeByteArrays.Length; i++)
            {
                ReadOnlySpan<byte> code = codeByteArrays[i];
                if (alignedOffset < cumlativeBase + code.Length)
                {
                    return alignedOffset + cumlativeBase;
                }

                cumlativeBase += (uint)code.Length;
            }

            return 0;
        }


        private static void ExtractSymbols(
            BinaryReader reader,
            AsmPublicSymbols symbols,
            byte[][] codeSizes,
            int codeSizeIndex,
            List<SGAssemblyLabel> dst)
        {
            reader.Seek(symbols.offset);

            for (int i = 0; i < symbols.length; i++)
            {
                byte[] bytes = reader.ReadBytes(SymbolEntrySize);
                SGSymbolEntry entry = MemoryMarshal.Read<SGSymbolEntry>(bytes);

                long pos = reader.GetPosition();
                reader.Seek(entry.nameOffset);
                bytes = reader.ReadBytes(StrLen(reader));
                reader.Seek(pos);

                SGAssemblyLabel label = new(Encoding.ASCII.GetString(bytes));
                if (entry.rva != 0)
                {
                    label.Resolve((int)(CalculateCodeBaseOffset(codeSizes, codeSizeIndex) + entry.rva));
                }

                dst.Add(label);
            }
        }

        private static void ExtractRelocations(
            BinaryReader reader,
            AsmSectionHeader relocations,
            List<SGAssemblyLabel> labels)
        {
            reader.Seek(relocations.offset);

            for (int i = 0; i < relocations.size; i++)
            {
                byte[] bytes = reader.ReadBytes(RelocEntrySize);
                AsmRelocation entry = MemoryMarshal.Read<AsmRelocation>(bytes);

                long pos = reader.GetPosition();
                reader.Seek(entry.nameOffset);
                bytes = reader.ReadBytes(StrLen(reader));
                reader.Seek(pos);

                string name = Encoding.ASCII.GetString(bytes);
                SGAssemblyLabel? label = labels.Find(m => m.Name == name);
                if (label is null)
                    continue;

                label.ResolveRelocation(entry.replaceOffset, entry.mode);
            }
        }

        private static void MergeBlock(ref byte[] dst, byte[][] blocks)
        {
            int pos = 0;
            byte[] currentBlock = blocks[0];

            Array.Resize(ref dst, currentBlock.Length);
            Array.Copy(currentBlock, 0, dst, pos, currentBlock.Length);
            pos += currentBlock.Length;

            for (int i = 1; i < blocks.Length; i++)
            {
                int lastLen = currentBlock.Length;

                currentBlock = blocks[i];
                Array.Resize(ref dst, lastLen + currentBlock.Length);
                Array.Copy(currentBlock, 0, dst, pos, currentBlock.Length);
                pos += currentBlock.Length;
            }
        }

        private static int StrLen(BinaryReader reader)
        {
            int length = 0;
            using (TemporaryPositionStream stream = new(reader.BaseStream))
            {
                int b;
                while ((b = stream.BaseStream.ReadByte()) != 0)
                {
                    switch (b)
                    {
                        case -1:
                        case 0:
                            return length;

                        default:
                            length++;
                            continue;
                    }
                }
            }

            return length;
        }
    }
}
