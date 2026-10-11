using System.Reflection.Metadata;

namespace IL2SG16.FastReflection
{
    internal readonly struct AssemblyRef
    {
        internal readonly string Name { get; }

        internal AssemblyRef(MetadataReader reader, AssemblyReferenceHandle handle)
        {
            AssemblyReference reference = reader.GetAssemblyReference(handle);
            Name = reader.GetString(reference.Name);
        }
    }
}
