using DOS.SDK.Build.Binary;
using SysExtensions;
using System;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace IL2SG16.FastReflection
{
    internal readonly struct MethodInfo
    {
        private readonly CLRLibraryReader m_reader;
        private readonly bool m_instance;
        private readonly string m_name;
        private readonly ParameterInfo[] m_params;
        private readonly MethodDefinition m_definition;
        private readonly TypeCache m_return;

        internal string Name => m_name;

        internal int RVA => IsImplemented ? m_definition.RelativeVirtualAddress : throw new InvalidOperationException("Cannot get RVA because the method is not implemented.");

        internal bool IsImplemented => m_definition.RelativeVirtualAddress != 0;

        internal bool IsPInvokeImpl => (m_definition.Attributes & System.Reflection.MethodAttributes.PinvokeImpl) != 0;

        internal bool IsInstance => m_instance;

        internal TypeInfo DeclaringType => new(m_reader, m_definition.GetDeclaringType());

        internal TypeCache ReturnType => m_return;

        internal ReadOnlySpan<ParameterInfo> Parameters => m_params;

        internal MethodInfo(CLRLibraryReader reader, MethodDefinitionHandle handle)
        {
            MethodDefinition definition = reader.MetadataReader.GetMethodDefinition(handle);
            ParameterHandleCollection collection = definition.GetParameters();

            var signature = definition.DecodeSignature(new CachedSignatureTypeProvider(), default);
            var header = signature.Header;
            if (header.IsInstance)
            {
                throw new InvalidOperationException("Cannot initialize with the static method constructor.");
            }

            ReadOnlySpan<ExtendedTypeCache> paramTypes = signature.ParameterTypes.AsSpan();
            CLRInternalHelpers.LoadLocalsTypes(paramTypes);

            m_instance = false;
            m_reader = reader;
            m_definition = definition;
            m_name = reader.MetadataReader.GetString(definition.Name);
            m_return = signature.ReturnType.type;
            m_params = CLRInternalHelpers.CreateParametersInternal(reader.MetadataReader, collection, paramTypes, false);            
        }
        
        internal MethodInfo(CLRLibraryReader reader, MethodDefinitionHandle handle, TypeInfo instance)
        {
            MethodDefinition definition = reader.MetadataReader.GetMethodDefinition(handle);
            ParameterHandleCollection collection = definition.GetParameters();

            DiagnosticHelpers.CurrentProcessingMember = $"{instance.Name}.{reader.MetadataReader.GetString(definition.Name)}(...)";
            var signature = definition.DecodeSignature(new CachedSignatureTypeProvider(), default);
            var header = signature.Header;

            DynamicSafeArray<ExtendedTypeCache> paramTypes = [];
            if (header.IsInstance)
            {
                paramTypes.Add(new()
                {
                    type = TypeCacheManager.Active.Add(
                        new() { name = instance.Name, kind = instance.IsStruct ? TypeCacheKind.Structure : TypeCacheKind.Class }).Value
                });
            }

            CLRInternalHelpers.LoadLocalsTypes(signature.ParameterTypes.AsSpan());
            paramTypes.AddMany(signature.ParameterTypes.AsSpan());
            DiagnosticHelpers.CurrentProcessingMember = string.Empty;

            m_reader = reader;
            m_definition = definition;
            m_instance = header.IsInstance;
            m_name = reader.MetadataReader.GetString(definition.Name);
            m_return = signature.ReturnType.type;
            m_params = CLRInternalHelpers.CreateParametersInternal(reader.MetadataReader, collection, paramTypes, header.IsInstance);            
        }
    }
}
