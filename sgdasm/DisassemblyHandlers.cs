using DOS.SDK.Build;
using DOS.SDK.Runtime.Structs;
using SysExtensions;
using SysExtensions.IO;
using System.Runtime.InteropServices;

namespace sgdasm
{
    internal static partial class DisassemblyHandlers
    {
        internal static _AsmLoader GetLoader(bool flat)
        {
            return flat ? LoadExeForDasmFlat : LoadExeForDasm;
        }

        internal static void WriteMetadata(this StreamWriter sw, ref readonly DisassemblyState state)
        {
            uint s = state.header.IsDefault() ? (uint)state.info.flatCodeSize : state.header.code.size;

            sw.WriteLine($"; Disassembly of {state.info.path}");
            sw.WriteLine("; ------");
            sw.WriteLine();
            if (!state.info.flat)
            {
                sw.WriteLine("; Metadata");
                sw.WriteLine("; ------");
                sw.WriteLine($"; Version: {ToVersion(state.header.artifactVersion)}");
                sw.WriteLine($"; GUID: {state.header.bin_uid}");
                sw.WriteLine($"; Type: {(AssemblyType)state.header.artifactType}");
                sw.WriteLine($"; Code Size: {s} bytes  | {s / 4} instructions");
                sw.WriteLine($"; Data Size: {state.header.data.size} bytes | {state.stringEntries + state.intEntries} entries");

                if (state.symbolFound)
                {
                    sw.WriteLine($"; Symbol found: {state.symbolPath}");
                    sw.WriteLine("; Symbol type: Portable file");
                }

                return;
            }

            sw.WriteLine("; Type: Flat");
            sw.WriteLine($"; Code RVA: 0x{state.info.flatCodeAddr:x4}");
            sw.WriteLine($"; Code Size: {s} bytes | {s / 4} instructions");
            sw.WriteLine($"; Data RVA: 0x{state.info.flatDataAddr:x4}");
            sw.WriteLine($"; Data Size: 0x{state.info.flatDataSize:x4}");
        }

        private static Version ToVersion(AsmVersion ver) => new((int)ver.major, (int)ver.minor, (int)ver.build, (int)ver.revision);

        internal static void ReadSymbols(this BinaryReader br, AsmPublicSymbols symbols, Dictionary<SGSymbolEntry, string> dictionary)
        {
            br.Seek(symbols.offset);

            for (int i = 0; i < symbols.length; i++)
            {
                int size = Marshal.SizeOf<SGSymbolEntry>();
                SGSymbolEntry entry = StructFactory.ToStruct<SGSymbolEntry>(br.ReadBytes(size));

                using TemporaryPositionStream stream = new(br.BaseStream);
                br.Seek(entry.nameOffset);

                if (dictionary.ContainsKey(entry))
                {
                    // Let's avoid an exception, but keep watch.
                    continue;
                }

                string str = br.ReadString(StrLen(br));
                dictionary.Add(entry, str);
            }
        }

        internal static void ReadRelocations(this BinaryReader br, SGVMHeader header, Dictionary<AsmRelocation, string> relocations)
        {
            br.Seek(header.rlCode.offset);

            for (int i = 0; i < header.rlCode.size; i++)
            {
                int size = Marshal.SizeOf<AsmRelocation>();
                AsmRelocation entry = StructFactory.ToStruct<AsmRelocation>(br.ReadBytes(size));

                using TemporaryPositionStream stream = new(br.BaseStream);
                br.Seek(entry.nameOffset);
                string value = br.ReadString(StrLen(br));
                relocations.Add(entry, value);
            }
        }

        internal static int StrLen(BinaryReader reader)
        {
            int len = 0;
            using TemporaryPositionStream rv = new(reader.BaseStream);

            int value;
            while ((value = rv.BaseStream.ReadByte()) != 0)
            {
                len++;
            }

            return len;
        }
    }

    internal delegate SGVMHeader _AsmLoader(DisassemblyInfo info, ref DisassemblyState state);
}
