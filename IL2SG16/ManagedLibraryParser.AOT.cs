using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binder;
using DOS.SDK.Build.Parsing;
using DOS.SDK.Build.Syntax.Emit;
using DOS.SDK.Build.Syntax.Intermediate;
using DOS.SDK.Build.Syntax.Stream;
using IL2SG16.Exports;
using IL2SG16.FastReflection;
using SysExtensions;
using System;
using System.Runtime.CompilerServices;

namespace IL2SG16
{
    internal class ManagedLibraryParser_AOT : BuildParser
    {
        private MethodCache m_firmwareEntryPoint = new()
        {
            name = "_boot_main",
            signature = SignatureKeyword.Global,
            returnType = CacheManager.Int.Value,
            parameters = [new() { name = "1_api" }]
        };

        private StrongBox<CompilerCache> m_cacheRef;
        private ReadOnlySafeArray<IRNode>? m_nodes;
        private readonly bool m_firmware;

        internal ReadOnlySafeArray<IRNode> IRTree => m_nodes is not null ? m_nodes : throw new InvalidOperationException("IR tree is not valid. Parse the code first.");

        internal ManagedLibraryParser_AOT(BuildOptions options, bool firmwareBuild) : base(options)
        {
            reporter = new(Language.SGC_IlCmp);
            m_firmware = firmwareBuild;
            m_cacheRef = new(new() { locals = [], reporter = new(Language.SGC_IlCmp), classes = [], globalMethods = [] });
        }

        internal override bool Parse(out ReadOnlySpan<Problem> problems)
        {
            DynamicSafeArray<IRNode> irNodes = [];
            irNodes.Preallocate(128);

            using TypeCacheManager tcManager = new();
            CLRTypeManager manager = new();
            CLRLibraryReader libReader = new(this.sourcePath);

            ReadOnlySpan<TypeInfo> types = libReader.GetTypeDefinitions();
            for (int i = 0; i < types.Length; i++)
            {
                manager.Save(types[i]);
            }

            //for (int i = 0; i < types.Length; i++)
            //{
            //    TypeInfo type = types[i];
            //    ReadOnlySpan<MethodInfo> methods = type.Methods;

            //    ClassCache cache = default;
            //    cache.name = type.Name;
            //    cache.structure = type.IsStruct;
            //    cache.methods = new MethodCache[methods.Length];

            //    for (int ii = 0; ii < methods.Length; ii++)
            //    {
            //        MethodInfo method = methods[ii];

            //        ref MethodCache mcache = ref cache.methods[ii];
            //        mcache.name = method.Name;
            //        mcache.external = method.IsPInvokeImpl;
            //        mcache.parameters = CLRInternalHelpers.ConvertToCache(method.Parameters);
            //        mcache.mangledId = MethodMangler.MangleFull(type.Name, mcache);

            //        if (mcache.external)
            //        {
            //            continue;
            //        }

            //        var localsTypes = libReader.ResolveLocals(method);
            //        mcache.variables = new LocalVariableCache[localsTypes.Length];
            //        for (int j = 0; j < localsTypes.Length; j++)
            //        {
            //            ref LocalVariableCache item = ref mcache.variables[j];
            //            item.name = $"1l_{j}";
            //            item.type = localsTypes[j].type;
            //        }
            //    }

            //    definitionCaches.Add(cache);
            //}

            ref CompilerCache cmpCache = ref m_cacheRef.Value;

            ReadOnlySpan<TypeInfo> managerTypes = manager.Types;
            using (CacheReader reader = new(m_cacheRef))
            {
                ReadOnlySpan<string> dependencies = options.ReferenceLibraries;
                for (int i = 0; i < dependencies.Length; i++)
                {
                    reader.LoadDependency(dependencies[i]);
                }

                for (int i = 0; i < managerTypes.Length; i++)
                {
                    TypeInfo info = managerTypes[i];
                    ReadOnlySpan<FieldInfo> fields = info.Fields;
                    MethodCache[] methodsToAdd = CLRInternalHelpers.ConvertToCache(libReader, m_firmware, info);

                    if (m_firmware && info.FullBaseTypeName == IntrinsicBinder.SDK_Bootloader)
                    {
                        m_cacheRef.Value.globalMethods.AddMany(methodsToAdd);
                        continue;
                    }

                    ClassCache cache = default;
                    cache.name = info.Name;
                    cache.structure = info.IsStruct;
                    cache.fields = new FieldCache[fields.Length];

                    uint offset = 0;
                    for (int ii = 0; ii < fields.Length; ii++)
                    {
                        FieldInfo field = fields[ii];
                        ref FieldCache cache1 = ref cache.fields[ii];
                        cache1.name = field.Name;
                        cache1.type = field.Type;
                        cache1.offset = offset;

                        offset += CacheManager.ComputeSize(cache1.type);
                    }

                    cache.methods = methodsToAdd;
                    cmpCache.classes.Add(cache);
                }
            }

            int startIndex = managerTypes.Length;
            managerTypes = manager.Types;
            using (CacheReader reader = new(m_cacheRef))
            {
                for (int i = startIndex; i < managerTypes.Length; i++)
                {
                    TypeInfo type = managerTypes[i];
                    ReadOnlySpan<MethodInfo> methods = type.Methods;

                    ClassCache cache = default;
                    cache.name = type.Name;
                    cache.structure = type.IsStruct;
                    cache.methods = new MethodCache[methods.Length];

                    for (int ii = 0; ii < methods.Length; ii++)
                    {
                        MethodInfo method = methods[ii];

                        ref MethodCache mcache = ref cache.methods[ii];
                        mcache.name = method.Name;
                        mcache.parameters = CLRInternalHelpers.ConvertToCache(method.Parameters);
                        mcache.mangledId = MethodMangler.MangleFull(type.Name, mcache);
                        mcache.variables = [];

                        if (method.IsPInvokeImpl)
                        {
                            mcache.attributes |= MethodCacheAttributes.Extern;
                        }
                    }

                    cmpCache.classes.Add(cache);
                }
            }

            using (CacheReader reader = new(m_cacheRef))
            {
                for (int i = 0; i < cmpCache.classes.Length; i++)
                {
                    TypeInfo type = managerTypes[i];
                    ClassCache cache = cmpCache.classes[i];
                    ReadOnlySpan<MethodInfo> methods = type.Methods;

                    for (int ii = 0; ii < methods.Length; ii++)
                    {
                        MethodCache mcache = cache.methods[ii];
                        MethodInfo method = methods[ii];

                        if (!method.IsImplemented)
                        {
                            continue;
                        }

                        DiagnosticHelpers.CurrentProcessingMember = $"{type.Name}.{method.Name}(...)";
                        reader.CopyLocalInfo(mcache);

                        IRBlockData data = libReader.ConvertToInstructionSet(method);
                        irNodes.Add(new MethodDeclNode(mcache, data.mainBlocks.ToArray()));

                        reader.ClearLocalDefinitions();
                        DiagnosticHelpers.CurrentProcessingMember = string.Empty;
                    }
                }
            }

            using (CacheReader reader = new(m_cacheRef))
            {
                ReadOnlySpan<string> dependencies = options.ReferenceLibraries;
                for (int i = 0; i < dependencies.Length; i++)
                {
                    reader.LoadDependency(dependencies[i]);
                }

                for (int i = 0; i < cmpCache.globalMethods.Length; i++)
                {
                    irNodes.Add(new MethodDeclNode(cmpCache.globalMethods[i], null!));
                }
            }

            m_nodes = irNodes;
            problems = reporter.Diagnostics;
            return !reporter.HasErrors;
        }

        internal CacheReader OpenCacheReader()
        {
            CacheReader reader = new(m_cacheRef);

            ReadOnlySpan<string> dependencies = options.ReferenceLibraries;
            for (int i = 0; i < dependencies.Length; i++)
            {
                reader.LoadDependency(dependencies[i]);
            }

            return reader;
        }
    }
}
