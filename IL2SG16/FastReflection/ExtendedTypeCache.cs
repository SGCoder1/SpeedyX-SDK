using DOS.SDK.Build.Binary;
using System.Reflection.Metadata;

namespace IL2SG16.FastReflection
{
    internal struct ExtendedTypeCache
    {
        internal TypeCache type;
        internal EntityHandle referringHandle;
        internal string referringAssembly;
        internal string namespaceName;
    }
}
