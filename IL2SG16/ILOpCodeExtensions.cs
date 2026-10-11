using System.Reflection.Metadata;

namespace IL2SG16
{
    internal static partial class ILOpCodeExtensions
    {
        /// <summary>
        /// <c>ldarg.#</c>, <c>ldarg.s</c>, <c>ldarg</c> (<paramref name="index"/> is -1 if last 2)
        /// </summary>
        internal static bool IsLoadArg(this ILOpCode code, out ILOperandInfo info)
        {
            switch (code)
            {
                case ILOpCode.Ldarg_0:
                case ILOpCode.Ldarg_1:
                case ILOpCode.Ldarg_2:
                case ILOpCode.Ldarg_3:
                    info = new() { index = code - ILOpCode.Ldarg_0 };
                    return true;

                case ILOpCode.Ldarg_s:
                    info = new() { index = -1, mode = ILOperandReadMode.uint8 };
                    return true;

                case ILOpCode.Ldarga_s:
                    info = new() { index = -1, mode = ILOperandReadMode.uint8, readAsAddress = true };
                    return true;

                case ILOpCode.Ldarg:
                    info = new() { index = -1, mode = ILOperandReadMode.uint16 };
                    return true;

                case ILOpCode.Ldarga:
                    info = new() { index = -1, mode = ILOperandReadMode.uint16, readAsAddress = true };
                    return true;

                default:
                    info = default;
                    return false;
            }
        }

        internal static bool IsLoadConstant(this ILOpCode code, out ILOperandInfo info)
        {
            switch (code)
            {
                case ILOpCode.Ldc_i4_m1:
                case ILOpCode.Ldc_i4_0:
                case ILOpCode.Ldc_i4_1:
                case ILOpCode.Ldc_i4_2:
                case ILOpCode.Ldc_i4_3:
                case ILOpCode.Ldc_i4_4:
                case ILOpCode.Ldc_i4_5:
                case ILOpCode.Ldc_i4_6:
                case ILOpCode.Ldc_i4_7:
                case ILOpCode.Ldc_i4_8:
                    info = new() { index = code - ILOpCode.Ldc_i4_0 };
                    return true;

                case ILOpCode.Ldc_i4_s:
                    info = new() { index = -1, mode = ILOperandReadMode.uint8 };
                    return true;

                case ILOpCode.Ldc_i4:
                    info = new() { index = -1, mode = ILOperandReadMode.uint16 };
                    return true;
                
                default:
                    info = default;
                    return false;
            }

        }

        /// <summary>
        /// <c>ldloc.#</c>, <c>ldloc</c>, <c>ldloc.s</c> (index = -1 if last 2)
        /// </summary>
        internal static bool IsLoadLocal(this ILOpCode code, out ILOperandInfo info)
        {
            switch (code)
            {
                case ILOpCode.Ldloc_0:
                case ILOpCode.Ldloc_1:
                case ILOpCode.Ldloc_2:
                case ILOpCode.Ldloc_3:
                    info = new() { index = code - ILOpCode.Ldloc_0 };
                    return true;

                case ILOpCode.Ldloc_s:
                    info = new() { index = -1, mode = ILOperandReadMode.uint8 };
                    return true;

                case ILOpCode.Ldloca_s:
                    info = new() { index = -1, mode = ILOperandReadMode.uint8, readAsAddress = true };
                    return true;

                case ILOpCode.Ldloc:
                    info = new() { index = -1, mode = ILOperandReadMode.uint16 };
                    return true;

                case ILOpCode.Ldloca:
                    info = new() { index = -1, mode = ILOperandReadMode.uint16, readAsAddress = true };
                    return true;

                default:
                    info = default;
                    return false;
            }
        }

        /// <summary>
        /// <c>stloc.#</c>, <c>stloca</c>, <c>stloca.s</c> (index = -1 if last 2)
        /// </summary>
        internal static bool IsStoreLocal(this ILOpCode code, out ILOperandInfo operand)
        {
            switch (code)
            {
                case ILOpCode.Stloc_0:
                case ILOpCode.Stloc_1:
                case ILOpCode.Stloc_2:
                case ILOpCode.Stloc_3:
                    operand = new() { mode = ILOperandReadMode.none, index = code - ILOpCode.Stloc_0 };
                    return true;

                case ILOpCode.Stloc_s:
                    operand = new() { index = -1, mode = ILOperandReadMode.uint8 };
                    return true;

                case ILOpCode.Stloc:
                    operand = new() { index = -1, mode = ILOperandReadMode.uint16 };
                    return true;

                default:
                    operand = default;
                    return false;
            }
        }

        /// <summary>
        /// <c>call</c>, <c>calli</c>, <c>callvirt</c>, <c>newobj</c>
        /// </summary>
        internal static bool IsCall(this ILOpCode code, out ILOperandInfo info)
        {
            switch (code)
            {
                case ILOpCode.Call:
                case ILOpCode.Calli:
                case ILOpCode.Callvirt:
                    info = new() { mode = ILOperandReadMode.etoken };
                    return true;
                case ILOpCode.Newobj:
                    info = new() { mode = ILOperandReadMode.etoken, createNewObj = true };
                    return true;

                default:
                    info = default;
                    return false;
            }
        }
    }

    internal struct ILOperandInfo
    {
        internal ILOperandReadMode mode;
        internal bool readAsAddress;
        internal bool createNewObj;
        internal int index;
    }

    internal enum ILOperandReadMode : byte
    {
        none,
        int8,
        uint8,
        int16,
        uint16,
        int32,
        uint32,
        etoken,
        ustring,
    }
}
