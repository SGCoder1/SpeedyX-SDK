using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binary.Sections;
using DOS.SDK.Build.BuildResources;
using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Syntax;
using DOS.SDK.Build.Syntax.Emit;
using DOS.SDK.Build.Syntax.Intermediate;
using DOS.SDK.Build.Syntax.Stream;
using DOS.SDK.Runtime.Processor;
using IL2SG16.Exports;
using Mono.Cecil;
using Mono.Cecil.Cil;
using SysExtensions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace IL2SG16
{
    internal sealed class ManagedLibraryParser : BuildParser
    {
        private CompilerCache m_cache;

        internal ManagedLibraryParser(BuildOptions options) : base(options)
        {
            reporter = new(Language.SGC_IlCmp);
        }

        internal override bool Parse(out ReadOnlySpan<Problem> problems)
        {
            int typeBase = 0;
            Stack<ValueNode> evalStack = [];

            using AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(sourcePath);
            ExportedILGenerator.AddExports(bios: true);

            foreach (var module in assembly.Modules)
            {
                m_cache.classes = new ClassCache[module.Types.Count];
                HashSet<TypeReference> used = [];

                for (int i = 0; i < module.Types.Count; i++)
                {
                    ref ClassCache cache = ref m_cache.classes[typeBase + i];
                    TypeDefinition type = module.Types[typeBase + i];

                    cache.name = type.Name;
                    cache.methods = new MethodCache[type.Methods.Count];
                    cache.fields = new FieldCache[type.Fields.Count];

                    for (int j = 0; j < type.Methods.Count; j++)
                    {
                        MethodDefinition method = type.Methods[j];
                        ref MethodCache mcache = ref cache.methods[j];
                        mcache.name = method.Name;

                        if (method.IsPInvokeImpl)
                            mcache.attributes |= MethodCacheAttributes.Extern;

                        if (method.IsConstructor)
                            mcache.attributes |= MethodCacheAttributes.Constructor;

                        if (method.HasGenericParameters)
                            mcache.attributes |= MethodCacheAttributes.Generic;
                    }
                }

                foreach (var type in module.Types)
                {
                    foreach (var method in type.Methods)
                    {
                        Debugger.WriteLine($"Current Method: {method.FullName}");

                        MethodBody body = method.Body;
                        if (body is null)
                        {
                            continue;
                        }

                        VariableDefinition[] vars = body.Variables.ToArray();
                        AsmCallingConvention conv = AsmCallingConvention.Normal;

                        SGAssemblyLabel label = new(MethodMangler.MangleFull(type.Name, ExportedILGenerator.CreateCache(method)));
                        label.Resolve(GetCurrentCodeOffset());
                        symbols.Add(label);

                        Code lastCode = 0;
                        object? lastOpr = null;

                        foreach (var il in body.Instructions)
                        {
                            OpCode fullOpc = il.OpCode;
                            object opr = il.Operand;
                            Code opc = fullOpc.Code;

                            Debugger.WriteLine($"Processing IL instruction: {fullOpc} {opr}");
                            Debugger.WriteLine($"Operand Type: {(opr != null ? opr.GetType() : "None")}");

                            if (opc.IsLoadArg(out bool asAddr, out int index))
                            {
                                if (asAddr)
                                {
                                }

                                if (index < 0)
                                {
                                }

                                if (method.IsConstructor)
                                {
                                    code.Add(new SGAssemblyInstruction(MnemonicOpcode.PUSH, conv.this_ptr.ToLowerString())); // parameter push: this*
                                    continue;
                                }

                                continue;
                            }

                            if (opc.IsLoadConstant(out index))
                            {
                                if (index < 0)
                                {
                                }

                                evalStack.Push(new AnyValueNode(index.ToString()));
                                continue;
                            }

                            if (opc.IsStoreLocal(out index))
                            {
                                if (lastCode.IsCall())
                                {
                                    if (lastOpr is not MethodReference mref)
                                    {
                                        throw new Exception();
                                    }

                                    // p3 = this* for .ctors, normal data for others
                                    code.Add(new SGAssemblyInstruction(MnemonicOpcode.ADD, "sp", $"{4 * mref.Parameters.Count}")); // deallocate stack
                                    continue;
                                }

                                code.Add(new SGAssemblyInstruction(MnemonicOpcode.NOP));
                            }

                            if (opc.IsLoadLocal(out asAddr, out index))
                            {
                                if (index < 0)
                                {
                                    if (opr is not VariableDefinition vdef)
                                    {
                                        throw new Exception();
                                    }

                                    if (asAddr)
                                    {
                                        // because of the stack behavior, reverse 
                                        // index to align, 
                                        // 
                                        // example:
                                        //   push param0 (sp-8)
                                        //   push param1 (sp-4)
                                        //   mv a0, [sp-8] (param0)

                                        code.Add(new SGAssemblyInstruction(MnemonicOpcode.MV, "a0", $"[sp+{(vars.Length - vdef.Index) * 4}]"));
                                        continue;
                                    }

                                    code.Add(new SGAssemblyInstruction(MnemonicOpcode.NOP));
                                }

                                code.Add(new SGAssemblyInstruction(MnemonicOpcode.NOP)); // stub
                            }

                            if (opc.IsCall())
                            {
                                if (opr is not MethodReference mref)
                                {
                                    throw new Exception();
                                }

                                MethodCache cache = ExportedILGenerator.CreateCache(mref.Resolve());
                                TypeReference declType = mref.DeclaringType;
                                if (!ExportedILGenerator.IsExportable(declType))
                                {
                                    m_cache.problems.Add(new Problem("", ProblemKind.Error, $"Unsupported type {declType.FullName} to convert.", null!));
                                    continue;
                                }

                                if (used.TryGetValue(declType, out var impl)) // basically cache
                                {

                                }

                                if (ExportedILGenerator.TryGetPatch(mref.DeclaringType, out impl))
                                {
                                    bool resolved = false;
                                    var def = impl.Resolve();
                                    var fns = def.Methods;
                                    used.Add(impl);

                                    for (int i = 0; i < fns.Count; i++)
                                    {
                                        var fn = fns[i];
                                        if (ExportedILGenerator.ExportMethodEqual(mref, fn))
                                        {
                                            bool intrinsic = fn.CustomAttributes.Any(m => m.AttributeType.Name == nameof(SGCodeIntrinsicMethod));
                                            bool replacement = fn.CustomAttributes.Any(m => m.AttributeType.Name == nameof(SGCodeReplacementMethod));

                                            if (replacement && cache.IsConstructor)
                                            {
                                                if (intrinsic)
                                                {
                                                    ExportedILGenerator.MapToAssembly(evalStack, fn);
                                                    resolved = true;
                                                    break;
                                                }

                                                ;
                                            }

                                            break;
                                        }
                                    }

                                    if (resolved)
                                        continue;
                                }

                                string typeName = declType.Name;
                                string mangled = MethodMangler.MangleFull(typeName, cache);

                                if (declType.Scope != type.Scope &&
                                    !m_cache.classes.Find(m => m.name == typeName).IsDefault())
                                {
                                    imports.Add(new SGAssemblyLabel(mangled));
                                }

                                if (opc == Code.Newobj)
                                {
                                    code.Add(new SGAssemblyInstruction(MnemonicOpcode.PUSH, "32")); // push allocs 4 bytes
                                    code.Add(new SGAssemblyInstruction(MnemonicOpcode.CALL, "__bios_malloc?I"));
                                    code.Add(new SGAssemblyInstruction(MnemonicOpcode.ADD, "sp", "4"));
                                    code.Add(new SGAssemblyInstruction(MnemonicOpcode.MV, "p7", conv.ret_val.ToLowerString()));
                                }

                                for (int i = 0; i < cache.parameters.Length; i++)
                                {
                                    if (lastCode.IsCall() && i == 0)
                                    {
                                        code.Add(new SGAssemblyInstruction(MnemonicOpcode.PUSH, conv.ret_val.ToLowerString()));
                                        continue;
                                    }

                                    LocalVariableCache param = cache.parameters[i];
                                    string obj = VirtualStack.ResolveParameter(evalStack);
                                    if (string.IsNullOrEmpty(obj))
                                    {
                                        throw new Exception();
                                    }

                                    code.Add(new SGAssemblyInstruction(MnemonicOpcode.PUSH, obj));
                                }

                                code.Add(new SGAssemblyInstruction(MnemonicOpcode.CALL, mangled));

                                lastCode = opc;
                                lastOpr = opr;
                                continue;
                            }

                            if (ILOptimizedMapper.Map.TryGetValue(opc, out var handler))
                            {
                                handler(il, evalStack, code);
                                lastCode = opc;
                                lastOpr = opr;
                                continue;
                            }

                            lastCode = opc;
                            lastOpr = opr;
                            throw il.OpCode.Code switch
                            {
                                _ => new NotImplementedException($"OpCode '{opc}' was not implemented or detected."),
                            };
                        }
                    }
                }
            }

            problems = m_cache.reporter.Diagnostics;
            return true;
        }
    }
}
