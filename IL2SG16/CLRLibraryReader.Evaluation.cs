using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binder;
using DOS.SDK.Build.BuildResources;
using DOS.SDK.Build.Syntax.Intermediate;
using IL2SG16.FastReflection;
using SysExtensions;
using System;
using System.Collections.Generic;
using System.Reflection.Metadata;

namespace IL2SG16
{
    partial class CLRLibraryReader
    {
        private static void HandleLdloc(ILOperandInfo operand, Stack<ValueNode> evaluation, ref BlobReader reader)
        {
            int index = ComputeActionIndex(operand, ref reader);
            var locals = CacheReader.Active.GetLocalDefinitions(false);
            evaluation.Push(NodeHelper.GetValueNode(locals[index]));
        }

        private static void HandleLdarg(ILOperandInfo operand, Stack<ValueNode> evaluation, ref BlobReader reader)
        {
            int index = ComputeActionIndex(operand, ref reader);
            var locals = CacheReader.Active.GetLocalDefinitions(true);
            evaluation.Push(NodeHelper.GetValueNode(locals[index]));
        }

        private void HandleLdstr(ILOperandInfo operand, Stack<ValueNode> evaluation, ref BlobReader reader)
        {
            if (operand.mode != ILOperandReadMode.ustring)
            {
                ExceptionHelpers.ThrowBadOperand();
            }

            UserStringHandle ush = reader.ReadUserStringHandle();
            string s = m_metadata.GetUserString(ush);
            evaluation.Push(ConstantValueNode<string>.CreateDirectly(s));
        }

        private void HandleLdconst(ILOperandInfo operand, Stack<ValueNode> evaluation, ref BlobReader reader)
        {
            switch (operand.mode)
            {
                case ILOperandReadMode.none:
                    evaluation.Push(ConstantValueNode<short>.CreateDirectly((short)operand.index));
                    return;

                default: throw new NotImplementedException();
            }
        }

        private void HandleCall(ILOperandInfo operand, Stack<ValueNode> evaluation, ref BlobReader reader, BlockNode blockToWrite)
        {
            if (operand.mode != ILOperandReadMode.etoken)
            {
                ExceptionHelpers.ThrowBadOperand();
            }

            DynamicSafeArray<InstructionNode> instructions = blockToWrite.Instructions;
            ReadOnlySpan<TypeCache> paramTypes = [];
            MethodCache callingCache = default;
            IntrinsicMethodKind kind = default;
            bool instance = false;
            bool funcImplVar = false;

            EntityHandle eh = reader.ReadEntityHandle();
            switch (eh.Kind)
            {
                case HandleKind.MethodDefinition:
                    {
                        MethodInfo info = new(this, (MethodDefinitionHandle)eh);
                        if (info.IsPInvokeImpl)
                        {
                            ExceptionHelpers.ThrowBadPlatform();
                        }

                        callingCache.name = info.Name;
                        callingCache.declType.name = info.DeclaringType.Name;
                        callingCache.returnType = info.ReturnType;
                        callingCache.parameters = CLRInternalHelpers.ConvertToCache(info.Parameters);
                        callingCache.mangledId = MethodMangler.MangleFull(callingCache.declType.name, callingCache);
                        break;
                    }

                case HandleKind.MemberReference:
                    {
                        MemberRef reference = new(m_metadata, (MemberReferenceHandle)eh);

                        paramTypes = reference.ParameterTypes;
                        callingCache = CreateMethod(reference);

                        if (CLRInternalHelpers.IsDirectObject(reference.Parent))
                        {
                            // Still handle it as a normal call.
                            for (int i = 0; i < paramTypes.Length; i++)
                            {
                                if (!evaluation.TryPop(out _))
                                {
                                    ExceptionHelpers.ThrowBadIL_Arg();
                                }
                            }

                            return;
                        }
                            
                        callingCache.declType.name = reference.Parent.FullName.TypeName;
                        if (IntrinsicBinder.IsIntrinsic(reference.ParentHandle, m_metadata, out var plug))
                        {
                            MemberReplacer replacer = MemberReplacer.FromProjectOptions(true);
                            MethodPlugResult result = replacer.GetReplacement(new(plug, reference.Name));

                            kind = result.Kind;
                            callingCache.name = result.Label;
                            callingCache.declType.name = result.TypeName;
                            paramTypes = result.Parameters;
                            funcImplVar = result.Variable;
                        }

                        if (operand.createNewObj && !funcImplVar)
                        {
                            TypeInfo info = Resolve(m_metadata, reference.ParentHandle);
                            ushort size = (ushort)ComputeSize(info);
                            instructions.Add(new UnaryInstructionNode(IRMnemonic.alloc, ConstantValueNode<ushort>.CreateDirectly(size)));
                        }

                        instance = reference.Name == ".ctor";
                        callingCache.mangledId = MethodMangler.MangleFull(callingCache.declType.name, callingCache);
                        callingCache.returnType = reference.Type;
                        break;
                    }

                default:
                    ExceptionHelpers.ThrowBadOperand();
                    break;
            }

            if (operand.createNewObj && !funcImplVar)
            {
                instructions.Add(new UnaryInstructionNode(IRMnemonic.putmem, VirtualRegisterValueNode.CreateReturnValue()));
            }

            switch (kind)
            {
                case IntrinsicMethodKind.sys_api_t__open_file:
                    // hard-coded arguments
                    evaluation.Push(ConstantValueNode<ushort>.CreateDirectly(1));
                    evaluation.Push(ConstantValueNode<ushort>.CreateDirectly(128));
                    break;
            }

            ValueNode[] args = new ValueNode[paramTypes.Length];
            for (int i = paramTypes.Length - 1; i >= 0; i--)
            {
                if (!evaluation.TryPop(out ValueNode? result))
                {
                    ExceptionHelpers.ThrowBadIL_Arg();
                }

                args[i] = result;
            }

            for (int i = 0; i < args.Length; i++)
            {
                instructions.Add(new UnaryInstructionNode(IRMnemonic.putmem, args[i]));
            }

            if (funcImplVar)
            {
                var locals = CacheReader.Active.GetLocalDefinitions(true);
                if (locals.IsEmpty)
                {
                    DiagnosticHelpers.WriteInvalidApiPass();
                    goto _end;
                }

                LocalVariableCache apiParam = locals[0];
                int ptrCount = CacheManager.CountPointerElements(apiParam.type);
                if (apiParam.type.name != "sys_api_t" || ptrCount == 0)
                {
                    DiagnosticHelpers.WriteInvalidApiPass();
                    goto _end;
                }

                switch (kind)
                {
                    case IntrinsicMethodKind.sys_api_t__open_file:
                        {
                            // instructions.Add(new UnaryInstructionNode(IRMnemonic.call, null));
                            break;
                        }
                }
            }

            if (string.IsNullOrEmpty(callingCache.mangledId))
            {
                throw new InvalidOperationException("An internal error occured: Invalid mangled function.");
            }

            ValueNode node = NodeHelper.GetValueNode(FindMode.Methods, callingCache.mangledId, 0, false);
            instructions.Add(new UnaryInstructionNode(operand.createNewObj && paramTypes.IsEmpty ? IRMnemonic.initobj : IRMnemonic.call, node));

        _end:
            if (operand.createNewObj || !EqualityComparer<TypeCache>.Default.Equals(callingCache.returnType, CacheManager.Null.Value))
            {
                evaluation.Push(VirtualRegisterValueNode.CreateReturnValue());
            }
        }

        private static void HandleStloc(ILOperandInfo operand, Stack<ValueNode> evaluation, ref BlobReader reader, BlockNode blockToWrite)
        {
            int index = ComputeActionIndex(operand, ref reader);
            var locals = CacheReader.Active.GetLocalDefinitionsRaw();

            if ((uint)index >= (uint)(locals.Length - 1))
            {
                DiagnosticHelpers.WriteBadLocalAccess();
                return;
            }

            ValueNode src = evaluation.Pop();
            ValueNode dst = NodeHelper.GetValueNode(locals[index + 1]);
            blockToWrite.Instructions.Add(new BinaryInstructionNode(IRMnemonic.load, dst, src));
        }

        private static TypeInfo Resolve(MetadataReader reader, EntityHandle handle)
        {
            switch (handle.Kind)
            {
                case HandleKind.TypeReference:
                    {
                        TypeRef typeRef = new(reader, (TypeReferenceHandle)handle);
                        CLRLibraryReader libReader = CLRLibraryContext.Default.Load(typeRef.ReferencingAssembly);

                        if (_FindType(libReader.GetTypeDefinitions(), typeRef, out TypeInfo result))
                        {
                            return result;
                        }

                        ReadOnlySpan<AssemblyRef> references = libReader.AssemblyReferences;
                        for (int i = 0; i < references.Length; i++)
                        {
                            CLRLibraryReader refReader = CLRLibraryContext.Default.Load(references[i]);
                            if (_FindType(refReader.GetTypeDefinitions(), typeRef, out result))
                            {
                                return result;
                            }
                        }

                        break;
                    }

                case HandleKind.TypeDefinition: break;
            }

            return default;
        }

        private static TypeRef GetReference(MetadataReader reader, EntityHandle handle)
        {
            switch (handle.Kind)
            {
                case HandleKind.TypeReference: return new(reader, (TypeReferenceHandle)handle);
                case HandleKind.TypeDefinition: return new(reader, (TypeDefinitionHandle)handle);
            }

            return default;
        }

        private static uint GetAllocationSize(MetadataReader reader, EntityHandle handle, out string typeName)
        {
            TypeInfo info = Resolve(reader, handle);


            typeName = string.Empty;
            return 0;
        }

        private static bool _FindType(ReadOnlySpan<TypeInfo> types, TypeRef tref, out TypeInfo result)
        {
            for (int i = 0; i < types.Length; i++)
            {
                TypeInfo info = types[i];
                if (info.Name == tref.FullName.TypeName)
                {
                    result = info;
                    return true;
                }
            }

            result = default;
            return false;
        }

        private static uint ComputeSize(TypeInfo type, bool addType = true)
        {
            if (addType)
            {
                CLRTypeManager.Active.Save(type);
            }

            uint size = 0;
            ReadOnlySpan<FieldInfo> fields = type.Fields;
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo field = fields[i];
                if (!KeywordParser.IsDefaultDataType(field.Type.name, out uint inc))
                {
                    inc = CacheReader.Active.GetClassSize(field.Type.name);
                }

                if (field.Type.IsPointer)
                {
                    inc += 2;
                }

                size += inc;
            }

            return size;
        }

        private static int ComputeActionIndex(ILOperandInfo operand, ref BlobReader reader)
        {
            return operand.mode switch
            {
                ILOperandReadMode.uint8 => reader.ReadByte(),
                ILOperandReadMode.uint16 => reader.ReadUInt16(),
                _ => operand.index
            };
        }

        private static MethodCache CreateMethod(MemberRef member)
        {
            MethodCache result = new() { name = member.Name, parameters = CreateParams(member.ParameterTypes) };
            if (member.Name == ".ctor")
            {
                result.attributes |= MethodCacheAttributes.Constructor;
            }

            return result;
        }

        private static MethodCache CreateMethod(MethodInfo info)
        {
            MethodCache result = new() { name = info.Name, parameters = CLRInternalHelpers.ConvertToCache(info.Parameters) };
            if (info.Name == ".ctor")
            {
                result.attributes |= MethodCacheAttributes.Constructor;
            }

            return result;
        }

        private static LocalVariableCache[] CreateParams(ReadOnlySpan<TypeCache> types)
        {
            LocalVariableCache[] result = new LocalVariableCache[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                ref LocalVariableCache item = ref result[i];
                item.name = $"1p_{i}";
                item.type = types[i];
            }

            return result;
        }
    }
}
