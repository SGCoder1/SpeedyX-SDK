using DOS.SDK.IO;
using DOS.SDK.System;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace tester
{
    internal class Program
    {
        static void Main()
        {
            SGFileStream sgfs = new SGFileStream("killer");
        }
    }

    internal class MainKernel : Kernel
    {
        protected override void Execute()
        {
            System.Console.WriteLine($"Custom String");
        }
    }
}
