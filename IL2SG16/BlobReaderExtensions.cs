using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace IL2SG16
{
    internal static class BlobReaderExtensions
    {
        internal static ILOpCode ReadILOpCode(this BlobReader reader)
        {
            byte b0 = reader.ReadByte();
            if (b0 == 0xFE)
            {
                return (ILOpCode)(0xFE00 | reader.ReadByte());
            }

            return (ILOpCode)b0;
        }
    }
}
