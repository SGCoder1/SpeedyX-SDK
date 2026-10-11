using Mono.Cecil.Cil;

namespace IL2SG16
{
    partial class ILOpCodeExtensions
    {
        /// <summary>
        /// <c>ldarg.#</c>, <c>ldarg.s</c>, <c>ldarg</c> (<paramref name="index"/> is -1 if last 2)
        /// </summary>
        internal static bool IsLoadArg(this Code code, out bool asAddr, out int index)
        {
            switch (code)
            {
                case Code.Ldarg_0:
                case Code.Ldarg_1:
                case Code.Ldarg_2:
                case Code.Ldarg_3:
                    asAddr = false;
                    index = code - Code.Ldarg_0;
                    return true;

                case Code.Ldarg_S:
                case Code.Ldarg:
                    asAddr = false;
                    index = -1;
                    return true;

                case Code.Ldarga_S:
                case Code.Ldarga:
                    asAddr = true;
                    index = -1;
                    return true;

                default:
                    index = -1;
                    asAddr = false;
                    return false;
            }
        }

        internal static bool IsLoadConstant(this Code code, out int value)
        {
            switch (code)
            {
                case Code.Ldc_I4_0:
                case Code.Ldc_I4_1:
                case Code.Ldc_I4_2:
                case Code.Ldc_I4_3:
                case Code.Ldc_I4_4:
                case Code.Ldc_I4_5:
                case Code.Ldc_I4_6:
                case Code.Ldc_I4_7:
                case Code.Ldc_I4_8:
                case Code.Ldc_I4_M1:
                    value = code - Code.Ldc_I4_0;
                    return true;
                case Code.Ldc_I4:
                case Code.Ldc_I4_S:
                    value = -2;
                    return true;
                default:
                    value = -1;
                    return false;
            }

        }

        /// <summary>
        /// <c>ldloc.#</c>, <c>ldloc</c>, <c>ldloc.s</c> (index = -1 if last 2)
        /// </summary>
        internal static bool IsLoadLocal(this Code code, out bool asAddr, out int index)
        {
            switch (code)
            {
                case Code.Ldloc_0:
                case Code.Ldloc_1:
                case Code.Ldloc_2:
                case Code.Ldloc_3:
                    index = code - Code.Ldloc_0;
                    asAddr = false;
                    return true;

                case Code.Ldloc:
                case Code.Ldloc_S:
                    index = -1;
                    asAddr = false;
                    return true;

                case Code.Ldloca:
                case Code.Ldloca_S:
                    index = -1;
                    asAddr = true;
                    return true;

                default:
                    index = -1;
                    asAddr = false;
                    return false;
            }
        }

        /// <summary>
        /// <c>stloc.#</c>, <c>stloca</c>, <c>stloca.s</c> (index = -1 if last 2)
        /// </summary>
        internal static bool IsStoreLocal(this Code code, out int index)
        {
            switch (code)
            {
                case Code.Stloc_0:
                    index = 0;
                    return true;

                case Code.Stloc_1:
                    index = 1;
                    return true;

                case Code.Stloc_2:
                    index = 2;
                    return true;

                case Code.Stloc_3:
                    index = 3;
                    return true;

                case Code.Stloc_S:
                case Code.Stloc:
                    index = -1;
                    return true;

                default:
                    index = -1;
                    return false;
            }
        }

        /// <summary>
        /// <c>call</c>, <c>calli</c>, <c>callvirt</c>, <c>newobj</c>
        /// </summary>
        internal static bool IsCall(this Code code)
        {
            switch (code)
            {
                case Code.Call:
                case Code.Calli:
                case Code.Callvirt:
                case Code.Newobj:
                    return true;

                default:
                    return false;
            }
        }
    }
}
