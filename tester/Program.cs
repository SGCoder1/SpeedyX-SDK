using DOS.SDK.IO;
using DOS.SDK.System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace tester
{
    internal class Program
    {
        // The C++ runtime will intercept this specific signature on its first execution
        [DllImport("kernel32.dll", ExactSpelling = true)]
        public static extern uint GetTickCount();

        static void Main()
        {
            MethodInfo? method = typeof(MainBootloader).GetMethod("BootStart");
            method?.Invoke(new MainBootloader(), [new FirmwareAPI() { }]);

            uint ms = GetTickCount();
            SGFileStream sgfs = new SGFileStream("killer");
        }
    }

    internal class MainBootloader : Bootloader
    {
        public override void BootStart(FirmwareAPI api)
        {
        }
    }
}
