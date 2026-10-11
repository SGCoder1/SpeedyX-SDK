using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binder;
using System.Reflection.Metadata;

namespace IL2SG16.FastReflection
{
    internal readonly struct ParameterInfo
    {
        private readonly string m_space;
        private readonly string m_name;
        private readonly int m_sequence;
        private readonly TypeCache m_type;
        private readonly bool m_this;

        internal int SequenceNumber => m_sequence;

        internal bool IsThisPointer => m_this;

        internal string Name => m_name;

        internal TypeCache Type => m_type;

        internal TypeInfoSlim FullTypeName => new(m_space, m_type.name);

        internal ParameterInfo(MetadataReader reader, ParameterHandle handle, ExtendedTypeCache extended)
        {
            Parameter parameter = reader.GetParameter(handle);
            m_name = reader.GetString(parameter.Name);
            m_sequence = parameter.SequenceNumber;
            m_type = extended.type;
            m_space = extended.namespaceName;
        }

        internal ParameterInfo(ExtendedTypeCache extendedThis)
        {
            m_this = true;
            m_space = extendedThis.namespaceName;
            m_type = extendedThis.type;
            m_name = string.Empty;
            m_sequence = -1;
        }
    }
}
