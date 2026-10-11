using System;
using System.Collections.Generic;
using System.Text;

namespace DOS.SDK.Build.Binder
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
    internal class PlugOverrideAttribute : Attribute
    {
    }
}
