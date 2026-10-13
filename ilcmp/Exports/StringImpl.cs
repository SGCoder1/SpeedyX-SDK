namespace ilcmp.Exports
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
