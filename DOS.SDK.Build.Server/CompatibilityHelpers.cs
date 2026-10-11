using DOS.SDK.Build.Server.MissingProtocol.Converters;
using LspTypes;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace DOS.SDK.Build.Server
{
    internal static class CompatibilityHelpers
    {
        internal static JsonSerializerOptions CreateNativeAOTCompatibleOptions()
        {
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
            options.Converters.Add(new TextDocumentSyncInitConverter());
            return options;
        }
    }
}
