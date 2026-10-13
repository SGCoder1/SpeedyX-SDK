using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace ilcmp
{
    internal static class BlobReaderExtensions
    {
        internal static ILOpCode ReadILOpCode(this ref BlobReader reader)
        {
            byte b0 = reader.ReadByte();
            if (b0 == 0xFE)
            {
                return (ILOpCode)(0xFE00 | reader.ReadByte());
            }

            return (ILOpCode)b0;
        }

        internal static EntityHandle ReadEntityHandle(this ref BlobReader reader)
        {
            return MetadataTokens.EntityHandle(reader.ReadInt32());
        }
        
        internal static UserStringHandle ReadUserStringHandle(this ref BlobReader reader)
        {
            return MetadataTokens.UserStringHandle(reader.ReadInt32());
        }
    }
}
