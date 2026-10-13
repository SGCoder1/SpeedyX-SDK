using DOS.SDK.Build.Binary;
using System.Reflection.Metadata;

namespace ilcmp.FastReflection
{
    internal struct ExtendedTypeCache
    {
        internal TypeCache type;
        internal EntityHandle referringHandle;
        internal string referringAssembly;
        internal string namespaceName;
    }
}
