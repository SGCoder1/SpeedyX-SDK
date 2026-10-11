using DOS.SDK.Build.Binary;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace IL2SG16.FastReflection
{
    internal readonly struct FieldInfo
    {
        private readonly string m_name;
        private readonly TypeCache m_type;
        private readonly int m_offset;

        internal int Offset => m_offset;

        internal string Name => m_name;

        internal TypeCache Type => m_type;

        internal FieldInfo(CLRLibraryReader reader, FieldDefinitionHandle handle)
        {
            FieldDefinition definition = reader.MetadataReader.GetFieldDefinition(handle);
            TypeInfo decl = new(reader, definition.GetDeclaringType());

            DiagnosticHelpers.CurrentProcessingMember = $"{decl.Name}.{reader.MetadataReader.GetString(definition.Name)}";
            m_type = definition.DecodeSignature(new CachedSignatureTypeProvider(), default).type;
            m_name = reader.MetadataReader.GetString(definition.Name);
            m_offset = definition.GetOffset();
            DiagnosticHelpers.CurrentProcessingMember = string.Empty;
        }
    }
}
