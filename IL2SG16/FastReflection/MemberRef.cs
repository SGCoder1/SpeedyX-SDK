using DOS.SDK.Build.Binary;
using SysExtensions;
using System;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace IL2SG16.FastReflection
{
    internal readonly struct MemberRef
    {
        private readonly EntityHandle m_hnd;
        private readonly TypeRef m_ref;
        private readonly TypeCache[] m_signature;
        private readonly MemberReferenceKind m_kind;
        private readonly bool m_params;
        private readonly string m_name;

        internal readonly MemberReferenceKind Kind => m_kind;

        internal TypeCache Type => m_signature[0];

        internal TypeRef Parent => m_ref;

        internal EntityHandle ParentHandle => m_hnd;

        internal ReadOnlySafeArray<TypeCache> ParameterTypes => GetSignatureInternal();

        internal readonly string Name => m_name;

        internal MemberRef(MetadataReader reader, MemberReferenceHandle handle)
        {
            MemberReference reference = reader.GetMemberReference(handle);
            m_name = reader.GetString(reference.Name);
            m_kind = reference.GetKind();
            m_hnd = reference.Parent;

            TypeRef tref = CLRInternalHelpers.GetReference(reader, reference.Parent);
            if (m_kind == MemberReferenceKind.Field)
            {
                m_signature = new TypeCache[1];
                m_signature[0] = reference.DecodeFieldSignature(new CachedSignatureTypeProvider(), default).type;
            }
            else
            {
                DynamicSafeArray<TypeCache> paramTypes = [];

                var signature = reference.DecodeMethodSignature(new CachedSignatureTypeProvider(), default);
                
                paramTypes.Add(signature.ReturnType.type);
                if (signature.Header.IsInstance)
                {
                    paramTypes.Add(
                        TypeCacheManager.Active.Add(new() { name = tref.FullName.TypeName, kind = TypeCacheKind.Class }).Value
                    );
                }

                for (int i = 0; i < signature.ParameterTypes.Length; i++)
                {
                    paramTypes.Add(signature.ParameterTypes[i].type);
                }

                m_signature = paramTypes;
                m_params = !signature.ParameterTypes.IsEmpty || signature.Header.IsInstance;
            }

            m_ref = tref;
        }

        private ReadOnlySafeArray<TypeCache> GetSignatureInternal()
        {
            if (m_kind != MemberReferenceKind.Method)
            {
                throw new InvalidOperationException("Cannot get the signature of a non-method member.");
            }

            return m_params ? ReadOnlySafeArray<TypeCache>.CreateFrom(m_signature, 1) : [];
        }
    }
}
