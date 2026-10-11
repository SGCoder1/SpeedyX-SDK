using DOS.SDK.Build.Binary;
using DOS.SDK.Build.Parsing;
using System;

namespace IL2SG16
{
    internal static class DiagnosticHelpers
    {
        internal static string? CurrentProcessingMember { get; set; }

        internal static void WriteBadLocalAccess() => CacheReader.Active.WriteErrorRaw("An internal error occured: Attempted to access an invalid local variable index.", null!);

        internal static void WriteBadEvalReadCount() =>
            CacheReader.Active.WriteErrorRaw("An internal error occured: The amount of values in the evaluation stack is less than the amount required.", null!);

        internal static void WriteUnsupportedFloatingPoints() =>
            CacheReader.Active.WriteErrorRaw($"{BuildParser.Active.Architecture} does not support floating-point numbers.", null!);

        internal static void WriteNotImportedFirmwareLibrary() => BuildParser.Active.Reporter.AddError(0x01, null!, 0, []);

        internal static void WriteInvalidApiPass()
        {
            string? member = CurrentProcessingMember;
            if (string.IsNullOrEmpty(member))
            {
                throw new InvalidOperationException("An internal error occured: Current processing method for diagnostics must have a value.");
            }

            BuildParser.Active.Reporter.AddError(0x02, null!, 0, member);
        }

        internal static void WriteUnsupportedLargeIntegers()
        {
            string? member = CurrentProcessingMember;
            if (string.IsNullOrEmpty(member))
            {
                throw new InvalidOperationException("An internal error occured: Current processing method for diagnostics must have a value.");
            }

            BuildParser parser = BuildParser.Active;
            parser.Reporter.AddWarning(0x01, null!, 0, member, parser.Architecture.ToString());
        }
    }
}
