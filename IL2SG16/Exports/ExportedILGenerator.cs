using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binary.Sections;
using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Syntax.Intermediate;
using DOS.SDK.Runtime.Processor;
using Mono.Cecil;
using SysExtensions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace IL2SG16.Exports
{
    internal static class ExportedILGenerator
    {
        private static readonly AssemblyDefinition s_export = AssemblyDefinition.ReadAssembly("IL2SG16.dll");
        private static readonly AssemblyDefinition s_ref = AssemblyDefinition.ReadAssembly("DOS.SDK.dll");

        internal static void AddExports(bool bios)
        {
            if (bios)
            {
                TypeDefinition type = s_ref.MainModule.GetType("DOS.SDK.Interop");
                for (int i = 0; i < type.Methods.Count; i++)
                {
                    var method = type.Methods[i];
                    var cache = CreateCache(method);
                    BuildParser.Active.Imports.Add(new SGAssemblyLabel(MethodMangler.Mangle(cache)));
                }
            }
        }

        internal static MethodCache CreateCache(MethodDefinition definition)
        {
            MethodCache cache = default;
            cache.name = definition.Name;
            cache.returnType = __as_sgcode_type(definition.ReturnType);
            cache.parameters = [.. definition.Parameters.Select(m => {
                LocalVariableCache c = default;
                c.name = m.Name;
                c.type = __as_sgcode_type(m.ParameterType);
                return c;
            })];

            if (definition.IsConstructor)
                cache.attributes |= MethodCacheAttributes.Constructor;

            if (definition.IsPInvokeImpl)
                cache.attributes |= MethodCacheAttributes.Extern;

            if (definition.ContainsGenericParameter || definition.IsGenericInstance)
                cache.attributes |= MethodCacheAttributes.Generic;

            return cache;
        }

        internal static bool IsExportable(TypeReference reference)
        {
            if (reference == null) return false;

            if (reference.IsNested)
            {
                return false;
            }

            if (!reference.Namespace.StartsWith("System") &&
                !reference.Namespace.StartsWith("DOS.SDK"))
            {
                return false;
            }

            switch (reference.Name)
            {
                case "Interop":
                case "SGFileStream":
                case "FileStream":
                    return true;
                default:
                    return false;
            }
        }

        internal static bool ExportMethodEqual(MethodReference left, MethodReference right)
        {
            bool lCtor = __ctor(left);
            bool rCtor = __ctor(right);
            bool name = left.FullName == right.FullName;

            if (lCtor || rCtor)
                name = lCtor && rCtor;

            return name && __param_equal(left, right)
                 && left.ReturnType.FullName == right.ReturnType.FullName;
        }

        internal static bool TryGetPatch(TypeReference reference, out TypeReference impl)
        {
            impl = null!;

            if (!IsExportable(reference))
                return false;

            foreach (var type in s_export.MainModule.Types)
            {
                if (type.Namespace != "IL2SG16.Exports")
                {
                    continue;
                }

                foreach (var a in type.CustomAttributes)
                {
                    if (a.AttributeType.Name == nameof(SGCodeExportPatch))
                    {
                        foreach (var arg in a.ConstructorArguments)
                        {
                            switch (arg.Value)
                            {
                                case CustomAttributeArgument sub:
                                    if (__handle_mono_typeref(reference, sub))
                                    {
                                        impl = type;
                                        return true;
                                    }
                                    break;
                                case CustomAttributeArgument[] arr:
                                    for (int i = 0; i < arr.Length; i++)
                                    {
                                        if (__handle_mono_typeref(reference, arr[i]))
                                        {
                                            impl = type;
                                            return true;
                                        }
                                    }
                                    break;
                            }
                        }
                    }
                }
            }

            return false;
        }

        internal static void MapToAssembly(Stack<ValueNode> evaluation, MethodReference mref)
        {
            MethodDefinition def = mref.Resolve();
            if (!def.CustomAttributes.Any(m => m.AttributeType.Name == nameof(SGCodeIntrinsicMethod)))
            {
                throw new InvalidOperationException("Method must be intrinsic.");
            }

            if (def.DeclaringType.FullName == typeof(FileStreamImpl).FullName)
            {
                if (__ctor(mref))
                {
                    ValueNode value = evaluation.Pop();
                    BuildParser.Active.Text.Add(new SGAssemblyInstruction(MnemonicOpcode.PUSH, $"[{value.Value}]"));
                    BuildParser.Active.Text.Add(new SGAssemblyInstruction(MnemonicOpcode.PUSH, "2"));
                    BuildParser.Active.Text.Add(new SGAssemblyInstruction(MnemonicOpcode.CALL, "bios_fopen?pCB"));
                    return;
                }
            }
        }

        private static bool __ctor(MethodReference mref) => mref.Name.EqualsAny("_ctor", ".ctor");

        private static bool __param_equal(MethodReference left, MethodReference right)
        {
            MethodDefinition lDef = left.Resolve();
            MethodDefinition rDef = right.Resolve();
            MethodDefinition rawCtor = lDef.IsConstructor ? lDef : rDef;
            int paramCount;

            if ((lDef.IsConstructor ? lDef : rDef).IsConstructor) // in case both plug implementations were passed
            {
                // aint no way this "if" statement is allowed
                paramCount = rawCtor.Parameters.Count + 1; // this*
            }
            else
            {
                paramCount = left.Parameters.Count;
            }

            int li = 0;
            int ri = 0;
            while (li < paramCount && ri < paramCount)
            {
                ParameterDefinition lp = left.Parameters[li]; // windows looking ahh name
                ParameterDefinition rp = right.Parameters[ri];

                if (lDef == rawCtor && ri == 0)
                {
                    if (left.DeclaringType.FullName != rp.ParameterType.FullName)
                    {
                        return false;
                    }

                    ri++;
                    continue;
                }

                if (rDef == rawCtor && li == 0)
                {
                    if (right.DeclaringType.FullName != lp.ParameterType.FullName)
                    {
                        return false;
                    }

                    li++;
                    continue;
                }

                if (lp.ParameterType.Name != rp.ParameterType.Name)
                {
                    return false;
                }

                li++;
                ri++;
            }

            return true;
        }

        private static bool __handle_mono_typeref(TypeReference reference, CustomAttributeArgument arg)
        {
            if (arg.Value is TypeReference _ref)
            {
                if (reference.Name == _ref.Name)
                {
                    return true;
                }
            }

            return false;
        }

        private static TypeCache __as_sgcode_type(TypeReference reference)
        {
            if (reference.Namespace != "System")
            {
                return new() { name = reference.Name };
            }

            TypeCache result = new() { name = reference.Name };
            if (reference.IsPointer)
            {
                result.kind.CombineFlag(TypeCacheKind.Pointer);
                result.name = result.name.Remove(result.name.Length - 1);
            }

            if (result.name == nameof(String))
            {
                result.kind.CombineFlag(TypeCacheKind.Pointer);
                result.name = "char";
                return result;
            }

            result.name = result.name switch
            {
                "Void" => "null",
                "Boolean" => "bool",
                "Byte" => "byte",
                "Char" => "char",
                "Int16" or "Int32" or "Int64" => "int",
                _ => string.Empty,
            };
            return result;
        }
    }
}
