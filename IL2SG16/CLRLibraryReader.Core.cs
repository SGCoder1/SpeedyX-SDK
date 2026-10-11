using IL2SG16.FastReflection;
using System;

namespace IL2SG16
{
    partial class CLRLibraryReader
    {
        private ReadOnlySpan<MethodInfo> GetMethodDefinitionsInternal()
        {
            m_methods ??= CLRInternalHelpers.CreateMethodDefinitionsInternal(this, m_metadata.MethodDefinitions);
            return m_methods;
        }
        
        private ReadOnlySpan<AssemblyRef> GetAssemblyReferencesInternal()
        {
            m_references ??= CLRInternalHelpers.CreateAssemblyReferencesInternal(m_metadata, m_metadata.AssemblyReferences);
            return m_references;
        }

        private ReadOnlySpan<TypeInfo> GetTypeDefinitionsInternal()
        {
            m_types ??= CLRInternalHelpers.CreateTypeDefinitionsInternal(this, m_metadata.TypeDefinitions);
            return m_types;
        }
    }
}
