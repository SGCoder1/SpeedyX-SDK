namespace mkdisk
{
    internal struct ArgumentOptions
    {
        internal string diskPath;
        internal string virtualPath;
        internal string importPath;
        internal int diskSize;
        internal int partitionSize;
        internal int partitionIndex;
        internal bool asHardDiskDrive;
        internal bool shouldForceYes;
        internal bool asBootable;
        internal DiskUseAction action;
    }

    internal enum DiskUseAction : byte
    {
        create = 1, // default
        addpart,
        list,
        read,
        write,
        init,
        format,
    }

    internal delegate void DiskUseActionHandler(ArgumentOptions context);

    internal static partial class DiskUseActionFactory
    {
        internal static DiskUseActionHandler Create(DiskUseAction action) => CreateFromEnum(action);
    }
}
