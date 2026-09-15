using LspTypes;
using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DOS.SDK.Build.Server.MissingProtocol.Converters
{
    internal class HoverContentsConverter : JsonConverter<SumType<string, MarkedString, MarkedString[], MarkupContent>>
    {
        public override SumType<string, MarkedString, MarkedString[], MarkupContent> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
            {
                return reader.GetString()!;
            }

            if (reader.TokenType == JsonTokenType.StartArray)
            {
                return JsonSerializer.Deserialize(ref reader, LanguageServerJsonContext.Default.MarkedStringArray)!;
            }

            if (reader.TokenType == JsonTokenType.StartObject)
            {
                if (typeToConvert == typeof(MarkedString))
                {
                    return JsonSerializer.Deserialize(ref reader, LanguageServerJsonContext.Default.MarkedString)!;
                }
                
                return new(JsonSerializer.Deserialize(ref reader, LanguageServerJsonContext.Default.MarkupContent)!);
            }

            throw new NotImplementedException();
        }

        public override void Write(Utf8JsonWriter writer, SumType<string, MarkedString, MarkedString[], MarkupContent> value, JsonSerializerOptions options)
        {
            switch (value.Value)
            {
                case string s:
                    writer.WriteStringValue(s);
                    break;
                case MarkedString ms:
                    JsonSerializer.Serialize(writer, ms, LanguageServerJsonContext.Default.MarkedString);
                    break;
                case MarkedString[] msa:
                    JsonSerializer.Serialize(writer, msa, LanguageServerJsonContext.Default.MarkedStringArray);
                    break;
                case MarkupContent mc:
                    JsonSerializer.Serialize(writer, mc, LanguageServerJsonContext.Default.MarkupContent);
                    break;
            }
        }
    }
}
