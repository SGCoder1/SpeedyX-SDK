using DOS.SDK.Build;
using DOS.SDK.Runtime.Structs;
using SysExtensions;
using System.Runtime.InteropServices;

namespace sgdasm
{
    partial class DisassemblyHandlers
    {
        private static SGVMHeader LoadExeForDasmFlat(DisassemblyInfo info, ref DisassemblyState state)
        {
            using BinaryReader br = new(File.OpenRead(info.path));

            state.symbols = [];
            state.relocations = [];
            if (info.flatCodeOffset == 0 && info.flatDataOffset == 0)
            {
                state.dataBytes = [];
                state.info.flatCodeSize = (int)br.BaseStream.Length;
                state.codeBytes = br.ReadBytes(state.info.flatCodeSize);
                return default;
            }

            if (info.flatCodeOffset > info.flatDataOffset)
            {
                br.BaseStream.Seek(info.flatCodeOffset, SeekOrigin.Begin);
                state.codeBytes = br.ReadBytes((int)(br.BaseStream.Length - info.flatCodeOffset));

                br.BaseStream.Seek(info.flatDataOffset, SeekOrigin.Begin);
                state.dataBytes = br.ReadBytes(info.flatCodeOffset - info.flatDataOffset);
                return default;
            }

            br.BaseStream.Seek(info.flatCodeOffset, SeekOrigin.Begin);
            state.codeBytes = br.ReadBytes(info.flatDataOffset - info.flatCodeOffset);

            br.BaseStream.Seek(info.flatDataOffset, SeekOrigin.Begin);
            state.dataBytes = br.ReadBytes((int)(br.BaseStream.Length - info.flatDataOffset));
            return default;
        }

        private static SGVMHeader LoadExeForDasm(DisassemblyInfo info, ref DisassemblyState state)
        {
            SGVMHeader binaryHeader;
            using (BinaryReader br = new(File.OpenRead(info.path)))
            {
                byte[] headerBytes = br.ReadBytes(Marshal.SizeOf<SGVMHeader>());

                binaryHeader = StructFactory.ToStruct<SGVMHeader>(headerBytes);
                if (!StructFactory.ValidateHeader(binaryHeader))
                {
                    Console.WriteLine($"Error: The binary you are trying to load is invalid.");
                    state.codeBytes = null!;
                    state.dataBytes = null!;
                    return default;
                }
                
                if (binaryHeader.artifactType == (ushort)AssemblyType.rlib)
                {
                    Console.WriteLine($"Error: Cannot disassemble a reference library.");
                    state.codeBytes = null!;
                    state.dataBytes = null!;
                    return default;
                }

                br.BaseStream.Seek(binaryHeader.code.offset, SeekOrigin.Begin);
                state.codeBytes = br.ReadBytes((int)binaryHeader.code.size);

                br.BaseStream.Seek(binaryHeader.data.offset, SeekOrigin.Begin);
                state.dataBytes = br.ReadBytes((int)binaryHeader.data.size);

                if (binaryHeader.artifactType == (ushort)AssemblyType.obj)
                {
                    br.ReadRelocations(binaryHeader, state.relocations);

                    if (!binaryHeader.exports.IsDefault())
                        br.ReadSymbols(binaryHeader.exports, state.symbols);

                    if (!binaryHeader.imports.IsDefault())
                        br.ReadSymbols(binaryHeader.imports, state.symbols);

                    if (!binaryHeader.symbols.IsDefault())
                        br.ReadSymbols(binaryHeader.symbols, state.symbols);
                }
            }

            return binaryHeader;
        }
    }
}
