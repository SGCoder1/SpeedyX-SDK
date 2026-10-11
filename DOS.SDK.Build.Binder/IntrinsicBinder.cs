using DOS.SDK.Build.Binary;
using DOS.SDK.Build.BuildResources;
using SysExtensions;
using System;
using System.Diagnostics;
using System.Reflection.Metadata;

namespace DOS.SDK.Build.Binder
{
    internal static partial class IntrinsicBinder
    {
        internal static bool IsIntrinsic(EntityHandle handle, MetadataReader reader, out TypeInfoSlim result)
        {
            string namespaceName = string.Empty;
            string typeName = string.Empty;

            switch (handle.Kind)
            {
                case HandleKind.TypeReference:
                    {
                        TypeReference tref = reader.GetTypeReference((TypeReferenceHandle)handle);

                        namespaceName = reader.GetString(tref.Namespace);
                        typeName = reader.GetString(tref.Name);
                        break;
                    }

                case HandleKind.TypeDefinition: Debug.Fail(BR.DbgFail_FeatureUnchecked); break;
                default: result = default; return false;
            }

            TypeInfoSlim plug = new(namespaceName, typeName);
            if (Array.IndexOf(AllPlugTypes, plug) >= 0)
            {
                result = plug;
                return true;
            }

            result = default;
            return false;
        }

        internal static string GetReplacementMember(MemberReferenceHandle handle, MetadataReader reader)
        {
            MemberReference member = reader.GetMemberReference(handle);
            MemberReferenceKind kind = member.GetKind();
            
            if (kind != MemberReferenceKind.Method || !IsIntrinsic(member.Parent, reader, out TypeInfoSlim fullTypeName))
            {
                return string.Empty;
            }

            string name = reader.GetString(member.Name);
            string[] members = GetMembers(fullTypeName);

            int index = members.IndexOf(name);
            if (index >= 0)
            {
                return members[index];
            }

            return string.Empty;
        }
    }

    internal record struct TypeInfoSlim(string Namespace, string TypeName);

    internal record struct MethodPlug(TypeInfoSlim Type, string Name);

    internal record struct MethodPlugResult(string TypeName, string Label, bool Variable, ReadOnlySafeArray<TypeCache> Parameters, IntrinsicMethodKind Kind);

    internal enum IntrinsicMethodKind : byte
    {
        _invalid,
        sys_api_t__open_file,
        sys_file_t__close,
        sys_file_t__flush,
        sys_file_t__read,
        sys_file_t__seek,
        sys_file_t__write,

    }
}
