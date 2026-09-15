using DOS.SDK.Build.Server;
using DOS.SDK.Build.Server.MissingProtocol.Converters;
using LspTypes;
using Newtonsoft.Json.Serialization;
using StreamJsonRpc;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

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

            JsonSerializerOptions options = new()
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                TypeInfoResolver = JsonTypeInfoResolver.Combine(
                    LanguageServerJsonContext.Default,
                    new DefaultJsonTypeInfoResolver()
                )
            };

            options.Converters.Add(new HoverContentsConverter());
            options.Converters.Add(new EnumValueCamelCaseConverter<CodeActionKind>());
            options.Converters.Add(new EnumValueCamelCaseConverter<CompletionItemTag>());
            options.Converters.Add(new EnumValueCamelCaseConverter<DiagnosticSeverity>());
            options.Converters.Add(new EnumValueCamelCaseConverter<DiagnosticTag>());
            options.Converters.Add(new EnumValueCamelCaseConverter<MarkupKind>());
            options.Converters.Add(new EnumValueCamelCaseConverter<TraceValue>());
            options.Converters.Add(new ParameterInformation_LabelConverter());
            options.Converters.Add(new StringOrMarkupContentConverter());

            SystemTextJsonFormatter formatter = new()
            {
                JsonSerializerOptions = options,
            };

            JsonRpc rpc = new(new HeaderDelimitedMessageHandler(output, input, formatter));
            SGAssemblyLangServer server = new(rpc);

            rpc.AddLocalRpcTarget(RpcTargetMetadata.FromShape<SGAssemblyLangServer>(), server, null);
            rpc.StartListening();
            rpc.Completion.Wait();
        }
    }
}
