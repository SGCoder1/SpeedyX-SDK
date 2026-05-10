using DOS.SDK.System;
using System.IO;

namespace sgvmemulator
{
    internal static class Extensions
    {
        /// <summary>
        /// Reads a block of bytes from the stream and writes them to the pointer of <see cref="DOSPtr"/>.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <param name="buffer">The pointer where data will be written to.</param>
        /// <param name="offset">The position of where the <paramref name="stream"/> reads from.</param>
        /// <param name="ptrOffset">The offset where the data will be written to.</param>
        /// <param name="count">The amount of bytes to be written.</param>
        /// <returns>The number of bytes read from the stream.</returns>
        internal static int Read(this FileStream stream, DOSPtr buffer, int offset, int ptrOffset, int count)
        {
            byte[] bytes = new byte[count];
            stream.Position = offset;

            int read = stream.Read(bytes, 0, count);
            Marshaller.BlockCopy(bytes, 0, buffer + ptrOffset, count);

            return read;
        }
    }
}
