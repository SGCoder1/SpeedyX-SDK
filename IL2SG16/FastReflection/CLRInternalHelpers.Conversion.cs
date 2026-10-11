using DOS.SDK.Build;
using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Binder;
using SysExtensions;
using System;

namespace IL2SG16.FastReflection
{
    partial class CLRInternalHelpers
    {
        internal static LocalVariableCache[] ConvertToCache(ReadOnlySpan<ParameterInfo> parameters)
        {
            LocalVariableCache[] result = new LocalVariableCache[parameters.Length];

            for (int i = 0; i < parameters.Length; i++)
            {
                ref LocalVariableCache cache = ref result[i];
                ref readonly ParameterInfo parameter = ref parameters[i];

                cache.name = parameter.IsThisPointer ? "1_t" : parameter.Name;
                cache.type = parameter.Type;

                if (parameter.FullTypeName == IntrinsicBinder.SDK_BootloaderAPI)
                {
                    int count = CacheManager.CountPointerElements(cache.type);
                    var firmwareApiRef = TypeCacheManager.Active.GetTypeRaw(new() { name = "sys_api_t", kind = TypeCacheKind.Structure });
                    if (firmwareApiRef == null)
                    {
                        DiagnosticHelpers.WriteNotImportedFirmwareLibrary();
                        continue;
                    }

                    cache.type = firmwareApiRef.Value;
                    for (int ii = 0; ii < count; ii++)
                    {
                        cache.type = CacheManager.ToPointer(in cache.type);
                    }
                }
            }

            return result;
        }

        internal static ReadOnlySafeArray<MethodCache> ConvertToCache(CLRLibraryReader reader, bool handleFirmwareEntry, TypeInfo declTypeInfo)
        {
            ReadOnlySpan<MethodInfo> methods = declTypeInfo.Methods;
            DynamicSafeArray<MethodCache> result = [];

            string declaringTypeName = declTypeInfo.Name;
            bool firmwareType = handleFirmwareEntry && declTypeInfo.FullBaseTypeName == IntrinsicBinder.SDK_Bootloader;
            if (firmwareType)
            {
                declaringTypeName = "globalFuncs";
            }

            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo method = methods[i];
                MethodCache cache = default;
                ReadOnlySpan<ParameterInfo> parameters = method.Parameters;

                bool external = method.IsPInvokeImpl;

                cache.name = method.Name;
                if (firmwareType)
                {
                    if (cache.name == ".ctor")
                    {
                        // Globals can't have constructors.
                        continue;
                    }

                    switch (cache.name)
                    {
                        case "BootStart":
                            cache.name = "_boot_main";
                            cache.signature |= SignatureKeyword.Global;
                            break;
                    }

                    parameters = parameters.Slice(1);
                }

                cache.returnType = method.ReturnType;
                cache.parameters = ConvertToCache(parameters);
                cache.mangledId = MethodMangler.MangleFull(declaringTypeName, cache);
                
                if (cache.name == ".ctor")
                {
                    cache.name = "ctor";
                    cache.attributes |= MethodCacheAttributes.Constructor;
                }

                if (declaringTypeName != "globalFuncs")
                {
                    cache.declType = TypeCacheManager.Active.GetTypeRaw(new() { name = declaringTypeName }).Value;
                }

                if (external)
                {
                    cache.attributes |= MethodCacheAttributes.Extern;
                    result.Add(cache);
                    continue;
                }

                var localsTypes = reader.ResolveLocals(method);
                cache.variables = new LocalVariableCache[localsTypes.Length];
                for (int ii = 0; ii < localsTypes.Length; ii++)
                {
                    ref LocalVariableCache item = ref cache.variables[ii];
                    item.name = $"1l_{ii}";
                    item.type = localsTypes[ii].type;
                }

                result.Add(cache);
            }

            return result;
        }
    }
}
