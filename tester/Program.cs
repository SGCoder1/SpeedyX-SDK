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
            //MethodInfo? method = typeof(MainBootloader).GetMethod("BootStart");
            //method?.Invoke(new MainBootloader(), [new FirmwareAPI() { }]);

            //uint ms = GetTickCount();

            int a = 2 + 1;
            int b = 3 + 2;
            int c = Add(a, b);
        }

        static int Add(int a, int b) => a + b;
    }

    internal sealed class MainBootloader : Bootloader
    {
        public override void BootStart(ref readonly FirmwareAPI api)
        {
        }
    }
}
