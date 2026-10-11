using SysExtensions;
using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace IL2SG16.FastReflection
{
    internal sealed class CLRTypeManager
    {
        private bool m_changed;
        private readonly DynamicSafeArray<TypeInfo> m_cache;
        private readonly Dictionary<TypeDefinitionHandle, TypeInfo> m_types;

        private static CLRTypeManager s_instance = null!;

        internal static CLRTypeManager Active => s_instance;

        internal ReadOnlySpan<TypeInfo> Types
        {
            get
            {
                if (m_changed)
                {
                    m_cache.Clear();
                    foreach (TypeInfo t in m_types.Values)
                    {
                        m_cache.Add(t);
                    }

                    m_changed = false;
                }

                return m_cache;
            }
        }

        internal CLRTypeManager()
        {
            m_types = [];
            m_cache = [];
            s_instance = this;
        }

        internal TypeInfo Load(CLRLibraryReader reader, TypeDefinitionHandle handle)
        {
            TypeInfo result = new(reader, handle);
            m_types.TryAdd(handle, result);
            m_changed = true;
            return result;
        }

        internal void LoadMany(CLRLibraryReader reader, TypeDefinitionHandleCollection handles)
        {
            m_changed = true;
            foreach (TypeDefinitionHandle handle in handles)
            {
                TypeInfo info = new(reader, handle);
                m_types.TryAdd(handle, info);
            }
        }

        internal void Save(TypeInfo info)
        {
            m_changed = true;
            m_types.TryAdd(info.RawHandle, info);
        }

        internal TypeInfo GetTypeRaw(TypeDefinitionHandle handle)
        {
            m_types.TryGetValue(handle, out TypeInfo result);
            return result;
        }

        internal bool Remove(TypeDefinitionHandle handle)
        {
            bool result = m_types.Remove(handle);
            if (!m_changed && result)
            {
                m_changed = true;
            }

            return result;
        }
        
        internal bool Remove(TypeDefinitionHandle handle, out TypeInfo info)
        {
            bool result = m_types.Remove(handle, out info);
            if (!m_changed && result)
            {
                m_changed = true;
            }

            return result;
        }
    }
}
