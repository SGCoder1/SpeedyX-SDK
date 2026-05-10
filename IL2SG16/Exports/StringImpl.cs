using System;
using System.Collections.Generic;
using System.Text;

namespace IL2SG16.Exports
{
    [SGCodeExportPatch(typeof(string))]
    internal static class StringImpl
    {
        internal static int get_Length(string _this)
        {
            return 1;
        }
    }
}
