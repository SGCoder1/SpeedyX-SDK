using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binder;
using DOS.SDK.Build.BuildResources;
using SysExtensions;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace IL2SG16.FastReflection
{
    internal struct TypeInfo
    {
        private readonly TypeDefinition m_definition;
        private readonly CLRLibraryReader m_reader;
        private readonly ExtendedTypeCache m_base;
        private readonly string m_name;
        private readonly string m_space;
        private TypeCache[] m_generics;
        private readonly TypeDefinitionHandle m_handle;

        internal readonly bool IsStruct => CLRInternalHelpers.IsValueType(m_reader, m_definition);

        internal readonly string Name => m_name;

        internal readonly string NamespaceName => m_space;

        internal readonly TypeCache BaseType => m_base.type;

        internal readonly TypeInfoSlim FullBaseTypeName => new(m_base.namespaceName, m_base.type.name);

        internal ReadOnlySafeArray<MethodInfo> Methods
        {
            get
            {
                field ??= CLRInternalHelpers.CreateMethodDefinitionsInternal(m_reader, m_definition.GetMethods(), this);
                return field;
            }
        }

        internal ReadOnlySafeArray<FieldInfo> Fields
        {
            get
            {
                field ??= CLRInternalHelpers.CreateFieldDefinitionsInternal(m_reader, m_definition.GetFields());
                return field;
            }
        }

        internal readonly TypeDefinitionHandle RawHandle => m_handle;

        internal TypeInfo(CLRLibraryReader reader, TypeDefinitionHandle handle)
        {
            TypeDefinition definition = reader.MetadataReader.GetTypeDefinition(handle);
            EntityHandle eHandle = definition.BaseType;

            if (!eHandle.IsNil)
            {
                switch (eHandle.Kind)
                {
                    case HandleKind.TypeReference:
                        {
                            TypeRef tref = new(reader.MetadataReader, (TypeReferenceHandle)eHandle);
                            if (!CLRInternalHelpers.IsDirectObject(tref)) // we do NOT care about System.Object here
                            {
                                m_base.type.name = tref.FullName.TypeName;
                                m_base.namespaceName = tref.FullName.Namespace;
                                m_base.referringHandle = eHandle;
                                m_base.referringAssembly = tref.ReferencingAssembly.Name;
                            }

                            break;
                        }

                    case HandleKind.TypeDefinition:
                        {
                            MetadataReader metadata = reader.MetadataReader;
                            TypeDefinition baseDef = metadata.GetTypeDefinition((TypeDefinitionHandle)eHandle);
                                                        
                            m_base.type.name = metadata.GetString(baseDef.Name);
                            m_base.namespaceName = metadata.GetString(baseDef.Namespace);
                            m_base.referringHandle = eHandle;
                            break;
                        }

                    default:
                        Debug.Fail(BR.DbgFail_FeatureUnchecked);
                        break;
                }
            }

            m_handle = handle;
            m_reader = reader;
            m_definition = definition;
            m_name = reader.MetadataReader.GetString(definition.Name);
            m_space = reader.MetadataReader.GetString(definition.Namespace);
            m_generics = CLRInternalHelpers.CreateGenericParameterTypesInternal(reader.MetadataReader, definition.GetGenericParameters());
        }

        internal static void LoadBaseType()
        {
        }
    }

    internal readonly struct TypeRef : IEquatable<TypeRef>
    {
        private readonly TypeInfoSlim m_info;
        private readonly AssemblyRef m_asm;

        internal TypeInfoSlim FullName => m_info;

        internal readonly AssemblyRef ReferencingAssembly => m_asm;

        internal TypeRef(MetadataReader reader, TypeReferenceHandle handle)
        {
            TypeReference reference = reader.GetTypeReference(handle);
            m_info = new(reader.GetString(reference.Namespace), reader.GetString(reference.Name));
            m_asm = new(reader, (AssemblyReferenceHandle)reference.ResolutionScope);
        }

        internal TypeRef(MetadataReader reader, TypeDefinitionHandle handle)
        {
            TypeDefinition definition = reader.GetTypeDefinition(handle);
            m_info = new(reader.GetString(definition.Namespace), reader.GetString(definition.Name));
        }

        public override int GetHashCode() => base.GetHashCode();

        public static bool operator ==(TypeRef left, TypeRef right) => left.Equals(right);

        public static bool operator !=(TypeRef left, TypeRef right) => !(left == right);

        public readonly bool Equals(TypeRef other) => EqualityComparer<TypeInfoSlim>.Default.Equals(this.m_info, other.m_info);

        public override bool Equals(object? obj)
        {
            return obj is TypeRef value && Equals(value);
        }
    }
}
