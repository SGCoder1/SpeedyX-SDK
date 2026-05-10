using System.Resources;

namespace sgvmemulator
{
    internal static class Resources
    {
        private static readonly ResourceManager _mgr = new(typeof(Form1));

        internal static int CharTopPx => int.Parse(_mgr.GetString("CharTopPx")!);

        internal static string DefaultGraphicsPath => _mgr.GetString("DefaultGraphicsPath")!;

    }
}
