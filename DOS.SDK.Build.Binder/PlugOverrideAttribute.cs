using System;

namespace DOS.SDK.Build.Binder
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
    internal class PlugOverrideAttribute : Attribute
    {
    }
}
