using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Syntax.Intermediate;
using IL2SG16.FastReflection;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace IL2SG16
{
    internal partial class CLRLibraryReader : IDisposable
    {
        private readonly PEReader m_reader;
        private readonly MetadataReader m_metadata;
        private AssemblyRef[]? m_references;
        private MethodInfo[]? m_methods;
        private TypeInfo[]? m_types;
        private readonly string m_path;

        internal ReadOnlySpan<AssemblyRef> AssemblyReferences => GetAssemblyReferencesInternal();

        internal AssemblyDefinition AssemblyDefinition => m_metadata.GetAssemblyDefinition();

        internal TypeDefinitionHandleCollection RawTypeDefinitions => m_metadata.TypeDefinitions;

        internal PEReader ImageReader => m_reader;

        internal MetadataReader MetadataReader => m_metadata;

        internal string LoadedPath => m_path;

        internal CLRLibraryReader(string path)
        {
            m_path = Path.GetFullPath(path);
            m_reader = new(File.OpenRead(path));
            m_metadata = m_reader.GetMetadataReader();
        }

        internal ReadOnlySpan<ExtendedTypeCache> ResolveLocals(MethodInfo info)
        {
            MethodBodyBlock block = m_reader.GetMethodBody(info.RVA);
            if (block.LocalSignature.IsNil)
            {
                return [];
            }

            StandaloneSignature signature = m_metadata.GetStandaloneSignature(block.LocalSignature);
            ImmutableArray<ExtendedTypeCache> localTypes = signature.DecodeLocalSignature(new CachedSignatureTypeProvider(), default);
            CLRInternalHelpers.LoadLocalsTypes(localTypes.AsSpan());
            return localTypes.AsSpan();
        }

        internal ReadOnlySpan<MethodInfo> GetMethodDefinitions() => GetMethodDefinitionsInternal();

        internal ReadOnlySpan<TypeInfo> GetTypeDefinitions() => GetTypeDefinitionsInternal();

        internal bool FindType(TypeCache cache, out TypeDefinitionHandle handle)
        {
            foreach (var hT in m_metadata.TypeDefinitions)
            {
                TypeDefinition def = m_metadata.GetTypeDefinition(hT);
                string name = m_metadata.GetString(def.Name);
                if (name == cache.name)
                {
                    handle = hT;
                    return true;
                }
            }

            handle = default;
            return false;
        }

        internal bool TryLoadType(TypeCache cache)
        {
            if (!FindType(cache, out var tdh))
            {
                return false;
            }

            CLRTypeManager.Active.Load(this, tdh);
            return true;
        }

        internal IRBlockData ConvertToInstructionSet(MethodInfo info)
        {
            IRBlockData blockData = default;
            blockData.mainBlocks = [];
            blockData.loopBlocks = [];
            blockData.endBlocks = [];
            blockData.mainBlocks.Add(new(".fn_start", []));

            Stack<ValueNode> evaluation = [];
            
            MethodBodyBlock block = m_reader.GetMethodBody(info.RVA);
            BlobReader reader = block.GetILReader();

            while (reader.RemainingBytes > 0)
            {
                ILOpCode code = reader.ReadILOpCode();
                if (code.IsLoadLocal(out ILOperandInfo opInfo))
                {
                    HandleLdloc(opInfo, evaluation, ref reader);
                    continue;
                }

                if (code.IsLoadConstant(out opInfo))
                {
                    HandleLdconst(opInfo, evaluation, ref reader);
                    continue;
                }

                if (code.IsLoadArg(out opInfo))
                {
                    HandleLdarg(opInfo, evaluation, ref reader);
                    continue;
                }

                if (code.IsStoreLocal(out opInfo))
                {
                    HandleStloc(opInfo, evaluation, ref reader, blockData.mainBlocks[0]);
                    continue;
                }

                if (code.IsCall(out opInfo))
                {
                    HandleCall(opInfo, evaluation, ref reader, blockData.mainBlocks[0]);
                    continue;
                }

                switch (code)
                {
                    case ILOpCode.Ldstr:
                        HandleLdstr(new() { mode = ILOperandReadMode.ustring }, evaluation, ref reader);
                        continue;
                }

                if (ILMapper.Map.TryGetValue(code, out var handler))
                {
                    handler(default, evaluation, blockData.mainBlocks[0]);
                    continue;
                }

                ExceptionHelpers.ThrowUnhandledILMne(code);
                continue;
            }

            return blockData;
        }

        internal void Dispose()
        {
            m_reader.Dispose();
        }

        void IDisposable.Dispose() => this.Dispose();
    }
}
