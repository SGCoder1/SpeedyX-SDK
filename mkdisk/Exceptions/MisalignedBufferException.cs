using DOS.SDK.IO;
using System;
using System.Diagnostics.CodeAnalysis;

namespace mkdisk.Exceptions
{
    internal sealed class MisalignedBufferException : Exception
    {
        internal MisalignedBufferException() : base("The buffer was not aligned to the sector size.") { }

        internal static void ThrowIfMisaligned(ReadOnlySpan<byte> buffer)
        {
            if ((buffer.Length % Disk.SectorSize) != 0)
            {
                _InternalThrow();
            }
        }

        [DoesNotReturn]
        private static void _InternalThrow() => throw new InvalidOperationException();
    }
}
