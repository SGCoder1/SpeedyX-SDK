namespace mkdisk
{
    partial class DiskUseActionFactory
    {
        private static DiskUseActionHandler CreateFromEnum(DiskUseAction action)
        {
            return action switch
            {
                DiskUseAction.create => __impl_create,
                DiskUseAction.list => __impl_list,
                DiskUseAction.read => null,
                DiskUseAction.write => null,
                DiskUseAction.init => __impl_init,
                DiskUseAction.format => __impl_format,
                _ => null,
            };
        }
    }
}
