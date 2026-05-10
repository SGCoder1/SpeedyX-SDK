using static DOS.SDK.Interop;

namespace BIOS_SGCProj
{
    /// <summary>
    /// The entry point class for SGCode. DO NOT CHANGE THE TYPE NAME.
    /// </summary>
    class __Globals
    {
        unsafe static void BiosMain(ref sys_api_t api)
        {
            api.stdout.write("Hello world in the firmware!");
        }
    }
}
