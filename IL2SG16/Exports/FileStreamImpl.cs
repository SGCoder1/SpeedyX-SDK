using DOS.SDK;
using DOS.SDK.IO;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace IL2SG16.Exports
{
    [SGCodeExportPatch(typeof(SGFileStream), typeof(FileStream))]
    internal static class FileStreamImpl
    {
    }
}
