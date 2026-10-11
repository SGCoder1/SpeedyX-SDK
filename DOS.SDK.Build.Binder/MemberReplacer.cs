using DOS.SDK.Build.Binary;
using System;

namespace DOS.SDK.Build.Binder
{
    internal abstract class MemberReplacer
    {
        internal static MemberReplacer FromProjectOptions(bool useFirmware)
        {
            return useFirmware ? new FirmwareMemberReplacer() : null!;
        }

        internal abstract MethodPlugResult GetReplacement(MethodPlug plug);
    }

    internal sealed class FirmwareMemberReplacer : MemberReplacer
    {
        internal override MethodPlugResult GetReplacement(MethodPlug plug)
        {
            if (IntrinsicBinder.IsFileStream(plug.Type))
            {
                string type = "sys_file_t";
                if (plug.Name == ".ctor")
                {
                    return new("sys_api_t", "open", true, [
                        CacheManager.ToPointer(in CacheManager.Char.Value),
                        CacheManager.Int.Value,
                        CacheManager.Int.Value],
                        IntrinsicMethodKind.sys_api_t__open_file);
                }

                switch (plug.Name)
                {
                    case "Flush":
                        return new(type, "flush", true, [], IntrinsicMethodKind.sys_file_t__flush);
                    case "Read":
                        return new(type, "read", true, [CacheManager.ToPointer(in CacheManager.Byte.Value), CacheManager.Int.Value], IntrinsicMethodKind.sys_file_t__read);
                    case "Seek":
                        return new(type, "seek", true, [CacheManager.Int.Value], IntrinsicMethodKind.sys_file_t__seek);
                    case "Write":
                        return new(type, "write", true, [CacheManager.ToPointer(in CacheManager.Byte.Value), CacheManager.Int.Value], IntrinsicMethodKind.sys_file_t__write);
                }
            }

            throw new NotImplementedException();
        }
    }
}
