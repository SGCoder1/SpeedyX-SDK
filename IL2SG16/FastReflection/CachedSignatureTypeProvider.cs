using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Parsing;
using System;
using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace IL2SG16.FastReflection
{
    internal readonly struct CachedSignatureTypeProvider : ISignatureTypeProvider<ExtendedTypeCache, TypeCache>
    {
        public readonly ExtendedTypeCache GetArrayType(ExtendedTypeCache elementType, ArrayShape shape)
        {
            throw new NotImplementedException();
        }

        public readonly ExtendedTypeCache GetByReferenceType(ExtendedTypeCache elementType)
        {
            ExtendedTypeCache result = elementType;
            result.type = CacheManager.ToPointer(ref elementType.type);
            return result;
        }

        public readonly ExtendedTypeCache GetFunctionPointerType(MethodSignature<ExtendedTypeCache> signature)
        {
            throw new NotImplementedException();
        }

        public readonly ExtendedTypeCache GetGenericInstantiation(ExtendedTypeCache genericType, ImmutableArray<ExtendedTypeCache> typeArguments)
        {
            // Method generics are not supported yet.
            return genericType;
        }

        public readonly ExtendedTypeCache GetGenericMethodParameter(TypeCache genericContext, int index)
        {
            ExtendedTypeCache result = default;
            result.type = TypeCacheManager.Active.Add(new() { name = $"TM{index}", kind = TypeCacheKind.Generic }).Value;
            return result;
        }

        public readonly ExtendedTypeCache GetGenericTypeParameter(TypeCache genericContext, int index)
        {
            ExtendedTypeCache result = default;
            result.type = TypeCacheManager.Active.Add(new() { name = $"TT{index}", kind = TypeCacheKind.Generic }).Value;
            return result;
        }

        public readonly ExtendedTypeCache GetModifiedType(ExtendedTypeCache modifier, ExtendedTypeCache unmodifiedType, bool isRequired)
        {
            // Type Modifiers are not supported yet.
            return unmodifiedType;
        }

        public readonly ExtendedTypeCache GetPinnedType(ExtendedTypeCache elementType)
        {
            throw new NotImplementedException();
        }

        public readonly ExtendedTypeCache GetPointerType(ExtendedTypeCache elementType)
        {
            throw new NotImplementedException();
        }

        public readonly ExtendedTypeCache GetPrimitiveType(PrimitiveTypeCode typeCode)
        {
            switch (typeCode)
            {
                case PrimitiveTypeCode.Void: return new() { type = CacheManager.Null.Value };
                case PrimitiveTypeCode.Boolean: return new() { type = CacheManager.Bool.Value };
                case PrimitiveTypeCode.Char: return new() { type = CacheManager.Char.Value };
                case PrimitiveTypeCode.SByte:
                case PrimitiveTypeCode.Byte:
                    return new() { type = CacheManager.Byte.Value };
                case PrimitiveTypeCode.Int16:
                case PrimitiveTypeCode.UInt16:
                case PrimitiveTypeCode.Int32:
                case PrimitiveTypeCode.UInt32:
                    return new() { type = CacheManager.Int.Value };
                case PrimitiveTypeCode.Int64:
                case PrimitiveTypeCode.UInt64:
                    DiagnosticHelpers.WriteUnsupportedLargeIntegers();
                    return new() { type = CacheManager.Int.Value };
                case PrimitiveTypeCode.Single:
                case PrimitiveTypeCode.Double:
                    DiagnosticHelpers.WriteUnsupportedFloatingPoints();
                    return new() { type = CacheManager.Error.Value };
                case PrimitiveTypeCode.IntPtr:
                case PrimitiveTypeCode.UIntPtr:
                    return new() { type = CacheManager.ToPointer(in CacheManager.Null.Value) };
                case PrimitiveTypeCode.String:
                    return new() { type = CacheManager.ToPointer(in CacheManager.Char.Value) };
                case PrimitiveTypeCode.Object:
                    return new() { type = CacheManager.ToPointer(in CacheManager.Null.Value) };
                default:
                    throw new InvalidOperationException("Unhandled or invalid type was given.");
            }
        }

        public readonly ExtendedTypeCache GetSZArrayType(ExtendedTypeCache elementType)
        {
            ExtendedTypeCache result = elementType;
            result.type = CacheManager.ToArray(ref elementType.type);
            return result;
        }

        public readonly ExtendedTypeCache GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
        {
            TypeDefinition definition = reader.GetTypeDefinition(handle);
            TypeCache result = new() { 
                name = reader.GetString(definition.Name), 
                kind = ((SignatureTypeKind)rawTypeKind) == SignatureTypeKind.ValueType ? TypeCacheKind.Structure : TypeCacheKind.Class
            };

            return new() { 
                type = TypeCacheManager.Active.Add(result).Value, 
                namespaceName = reader.GetString(definition.Namespace), 
                referringHandle = handle, 
                referringAssembly = "$current" 
            };
        }

        public readonly ExtendedTypeCache GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
        {
            TypeRef reference = new(reader, handle);
            TypeCache result = new() {
                name = reference.FullName.TypeName, 
                kind = ((SignatureTypeKind)rawTypeKind) == SignatureTypeKind.ValueType ? TypeCacheKind.Structure : TypeCacheKind.Class
            };

            return new() { 
                type = TypeCacheManager.Active.Add(result).Value,
                namespaceName = reference.FullName.Namespace,
                referringHandle = handle, 
                referringAssembly = reference.ReferencingAssembly.Name };
        }

        public readonly ExtendedTypeCache GetTypeFromSpecification(MetadataReader reader, TypeCache genericContext, TypeSpecificationHandle handle, byte rawTypeKind)
        {
            throw new NotImplementedException();
        }
    }
}
