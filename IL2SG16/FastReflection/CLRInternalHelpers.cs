using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binder;
using SysExtensions;
using System;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace IL2SG16.FastReflection
{
    internal static partial class CLRInternalHelpers
    {
        private static readonly TypeInfoSlim CLR_Object = new("System", "Object");
        private static readonly TypeInfoSlim CLR_Struct = new("System", "ValueType");

        internal static MethodInfo[] CreateMethodDefinitionsInternal(
            CLRLibraryReader reader,
            MethodDefinitionHandleCollection collection, 
            TypeInfo info = default)
        {
            MethodInfo[] result = new MethodInfo[collection.Count];

            int index = 0;
            foreach (MethodDefinitionHandle mh in collection)
            {
                if (mh.IsNil)
                {
                    throw new InvalidProgramException("The library loaded is invalid because the method definitions are corrupted.");
                }

                result[index++] = info.IsDefault() ? new(reader, mh) : new(reader, mh, info);
            }

            return result;
        }

        internal static TypeInfo[] CreateTypeDefinitionsInternal(CLRLibraryReader reader, TypeDefinitionHandleCollection collection)
        {
            TypeInfo[] result = new TypeInfo[collection.Count];

            int index = 0;
            foreach (TypeDefinitionHandle th in collection)
            {
                if (th.IsNil)
                {
                    throw new InvalidProgramException("The library loaded is invalid because the type definitions are corrupted.");
                }

                result[index++] = new(reader, th);
            }

            return result;
        }

        internal static FieldInfo[] CreateFieldDefinitionsInternal(CLRLibraryReader reader, FieldDefinitionHandleCollection collection)
        {
            FieldInfo[] result = new FieldInfo[collection.Count];

            int index = 0;
            foreach (FieldDefinitionHandle fh in collection)
            {
                if (fh.IsNil)
                {
                    throw new InvalidProgramException("The library loaded is invalid because the field definitions are corrupted.");
                }

                result[index++] = new(reader, fh);
            }

            return result;
        }

        internal static TypeCache[] CreateGenericParameterTypesInternal(MetadataReader reader, GenericParameterHandleCollection collection)
        {
            TypeCache[] result = new TypeCache[collection.Count];

            for (int i = 0; i < collection.Count; i++)
            {
                GenericParameterHandle gh = collection[i];
                if (gh.IsNil)
                {
                    throw new InvalidProgramException("The library loaded is invalid because the field definitions are corrupted.");
                }

                GenericParameter parameter = reader.GetGenericParameter(gh);
                ref TypeCache tc = ref result[i++];
                tc.name = reader.GetString(parameter.Name);
                tc.kind = TypeCacheKind.Generic;
            }

            return result;
        }

        internal static AssemblyRef[] CreateAssemblyReferencesInternal(MetadataReader reader, AssemblyReferenceHandleCollection collection)
        {
            AssemblyRef[] result = new AssemblyRef[collection.Count];

            int index = 0;
            foreach (AssemblyReferenceHandle ah in collection)
            {
                if (ah.IsNil)
                {
                    throw new InvalidProgramException("The library loaded is invalid because the assembly references are corrupted.");
                }

                result[index++] = new(reader, ah);
            }

            return result;
        }

        internal static ParameterInfo[] CreateParametersInternal(
            MetadataReader reader,
            ParameterHandleCollection collection,
            ReadOnlySpan<ExtendedTypeCache> paramTypes,
            bool instance)
        {
            ParameterInfo[] result = new ParameterInfo[paramTypes.Length];

            int drag = 0;
            for (int i = 0; i < result.Length; i++)
            {
                if (instance && i == 0)
                {
                    drag++;
                    result[i] = new(paramTypes[i]);
                    continue;
                }

                ParameterHandle ph = collection.ElementAt(i - drag);
                if (ph.IsNil)
                {
                    throw new InvalidProgramException("The library loaded is invalid because the parameters are corrupted.");
                }

                ParameterInfo info = new(reader, ph, paramTypes[i]);
                result[i] = info;
            }

            return result;
        }

        internal static TypeRef GetReference(MetadataReader reader, EntityHandle handle)
        {
            switch (handle.Kind)
            {
                case HandleKind.TypeReference: return new(reader, (TypeReferenceHandle)handle);
                case HandleKind.TypeDefinition: return new(reader, (TypeDefinitionHandle)handle);
            }

            return default;
        }

        internal static void LoadLocalsTypes(ReadOnlySpan<ExtendedTypeCache> paramTypes)
        {
            for (int i = 0; i < paramTypes.Length; i++)
            {
                ExtendedTypeCache extended = paramTypes[i];
                if (extended.type.IsPrimitive)
                {
                    continue;
                }

                EntityHandle handle = extended.referringHandle;
                if (handle.IsNil)
                {
                    continue;
                }

                CLRLibraryReader reader = CLRLibraryContext.Default.Load(extended.referringAssembly + ".dll");
                switch (handle.Kind)
                {
                    case HandleKind.TypeReference:
                        {
                            TypeRef reference = new(reader.MetadataReader, (TypeReferenceHandle)handle);
                            CLRLibraryReader libReader = CLRLibraryContext.Default.Load(reference.ReferencingAssembly);
                            libReader.TryLoadType(extended.type);
                            break;
                        }
                    case HandleKind.TypeDefinition:
                        CLRTypeManager.Active.Load(reader, (TypeDefinitionHandle)handle);
                        break;
                }
            }
        }

        internal static bool IsDirectObject(TypeRef reference)
        {
            return reference.FullName == CLR_Object && reference.ReferencingAssembly.Name == "System.Runtime";
        }

        internal static bool IsValueType(CLRLibraryReader reader, TypeDefinition definition)
        {
            EntityHandle baseTypeHandle = definition.BaseType;
            if (baseTypeHandle.IsNil)
            {
                return false;
            }

            switch (baseTypeHandle.Kind)
            {
                case HandleKind.TypeReference:
                    TypeRef baseTypeRef = new(reader.MetadataReader, (TypeReferenceHandle)baseTypeHandle);
                    return baseTypeRef.FullName == CLR_Struct;

                case HandleKind.TypeDefinition:
                    TypeRef baseTypeInfo = new(reader.MetadataReader, (TypeDefinitionHandle)baseTypeHandle);
                    return baseTypeInfo.FullName == CLR_Struct;

            }

            return false;
        }
    }
}
