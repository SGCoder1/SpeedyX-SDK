namespace DOS.SDK.Build.Binder
{
    partial class IntrinsicBinder
    {
        internal static readonly TypeInfoSlim Cor_Console = new("System", "Console");
        internal static readonly TypeInfoSlim Cor_FileStream = new("System.IO", "FileStream");

        internal static readonly TypeInfoSlim SDK_Bootloader = new("DOS.SDK.System", "Bootloader");
        internal static readonly TypeInfoSlim SDK_Console = new("DOS.SDK.System", "Console");
        internal static readonly TypeInfoSlim SDK_FileStream = new("DOS.SDK.IO", "SGFileStream");
        internal static readonly TypeInfoSlim SDK_BootloaderAPI = new("DOS.SDK.System", "FirmwareAPI");


        private static readonly TypeInfoSlim[] AllPlugTypes = [Cor_Console, Cor_FileStream, SDK_Console, SDK_FileStream];

        internal static bool IsFileStream(TypeInfoSlim plug) => plug == Cor_FileStream || plug == SDK_FileStream;

        private static string[] GetMembers(TypeInfoSlim type)
        {
            if (type == SDK_Console || type == Cor_Console)
            {
                return ["Write", "WriteLine"];
            }

            if (type == SDK_FileStream || type == Cor_FileStream)
            {
                return ["Flush", "Read", "Seek", "Write"];
            }

            return [];
        }
    }
}
