using DOS.SDK.IO;
using System.IO;

namespace ilcmp.Exports
{
    [SGCodeExportPatch(typeof(SGFileStream), typeof(FileStream))]
    internal static class FileStreamImpl
    {
    }
}
