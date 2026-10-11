using DOS.SDK.Build.Parsing;
using Mono.Cecil.Cil;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection.Metadata;

namespace IL2SG16
{
    internal static class ExceptionHelpers
    {
        [DoesNotReturn]
        internal static void ThrowBadOperand() => throw new InvalidOperationException("Either the operand is invalid or it has not been detected.");

        [DoesNotReturn]
        internal static void ThrowBadPlatform() => 
            throw new PlatformNotSupportedException($"Cannot call into P/Invoke functions because {BuildParser.Active.Architecture} does not support it.");

        [DoesNotReturn]
        internal static void ThrowBadIL_Arg() => throw new InvalidOperationException("Invalid amount of arguments, likely because the IL is corrupted.");

        [DoesNotReturn]
        internal static void ThrowUnhandledILMne(ILOpCode code) => throw new NotImplementedException($"Opcode '{code}' was not implemented or detected.");

        [DoesNotReturn]
        internal static void ThrowInternal_BadIRMne() => throw new InvalidOperationException("An internal error occured: Invalid mnemonic.");
    }
}
