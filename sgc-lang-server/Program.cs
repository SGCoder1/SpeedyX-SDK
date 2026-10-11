using DOS.SDK.Build.Server;
using StreamJsonRpc;
using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace sgc_lang_server
{
    internal class Program
    {
        static void Main(string[] args)
        {
#if DEBUG
            SGCLogger.WriteLine("Language Server started.");
            Debugger.Launch();
#endif

            Stream input = Console.OpenStandardInput();
            Stream output = Console.OpenStandardOutput();

            JsonSerializerOptions options = CompatibilityHelpers.CreateNativeAOTCompatibleOptions();
            SystemTextJsonFormatter aotFormatter = new()
            {
                JsonSerializerOptions = options,
            };

            JsonRpc rpc = new(new HeaderDelimitedMessageHandler(output, input, aotFormatter));
            SGCodeLangServer server = new(rpc);

            rpc.AddLocalRpcTarget(RpcTargetMetadata.FromShape<SGCodeLangServer>(), server, null);
            rpc.StartListening();
            rpc.Completion.Wait();
        }
    }
}
