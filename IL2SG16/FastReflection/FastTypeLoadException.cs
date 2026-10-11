using System;

namespace IL2SG16.FastReflection
{
    internal class FastTypeLoadException : TypeLoadException
    {
        internal FastTypeLoadException(TypeRef reference) :
            base($"Unable to find the corresponding type {reference.FullName.Namespace + "." + reference.FullName.TypeName}.")
        {
        }

        internal FastTypeLoadException(TypeRef reference, string referencingAssembly) :
            base($"Unable to find the corresponding type {reference.FullName.Namespace + "." + reference.FullName.TypeName}. " +
                $"A search attempt was made in {referencingAssembly}.")
        {
        }
    }
}
