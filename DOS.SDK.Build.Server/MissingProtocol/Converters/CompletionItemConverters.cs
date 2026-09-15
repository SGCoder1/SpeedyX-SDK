using LspTypes;
using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DOS.SDK.Build.Server.MissingProtocol.Converters
{
    internal class CompletionItemDocumentationConverter : JsonConverter<SumType<string, MarkupContent>>
    {
        public override SumType<string, MarkupContent> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.StartObject)
            {
                return JsonSerializer.Deserialize<MarkupContent>(ref reader, options)!;
            }

            return reader.GetString()!;
        }

        public override void Write(Utf8JsonWriter writer, SumType<string, MarkupContent> value, JsonSerializerOptions options)
        {
            JsonSerializer.Serialize(writer, value.Value, options);
        }
    }
}
