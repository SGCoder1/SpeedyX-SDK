using StreamJsonRpc;
using System;
using System.Diagnostics;
using System.IO;

namespace sgc_lang_server
{
    internal class Program
    {
        static void Main(string[] args)
        {
#if DEBUG
            SGCLogger.WriteLine("Language Server started.");
#endif

            Stream input = Console.OpenStandardInput();
            Stream output = Console.OpenStandardOutput();

            JsonRpc rpc = new(output, input);
            SGCodeLangServer server = new(rpc);

            rpc.AddLocalRpcTarget(server);
            rpc.StartListening();
            rpc.Completion.Wait();
        }
    }
}
