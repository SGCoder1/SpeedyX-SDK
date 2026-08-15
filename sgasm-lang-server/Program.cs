using StreamJsonRpc;

namespace sgasm_lang_server
{
    internal class Program
    {
        static void Main(string[] args)
        {
#if DEBUG
            ASMLogger.WriteLine("Language Server started.");
#endif

            Stream input = Console.OpenStandardInput();
            Stream output = Console.OpenStandardOutput();

            JsonRpc rpc = new(output, input);
            LangServer server = new(rpc);

            rpc.AddLocalRpcTarget(server);
            rpc.StartListening();
            rpc.Completion.Wait();
        }
    }
}
