using LspTypes;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DOS.SDK.Build.Server.MissingProtocol.Converters
{
    internal class StringOrMarkupContentConverter : JsonConverter<SumType<string, MarkupContent>>
    {
        public override SumType<string, MarkupContent> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            throw new NotImplementedException();
        }

        public override void Write(Utf8JsonWriter writer, SumType<string, MarkupContent> value, JsonSerializerOptions options)
        {
            if (value.Value is string s)
            {
                writer.WriteStringValue(s);
                return;
            }

            JsonSerializer.Serialize(writer, value.Value, LanguageServerJsonContext.Default.MarkupContent);
        }
    }
    
    internal class ParameterInformation_LabelConverter : JsonConverter<SumType<string, Tuple<uint, uint>>>
    {
        public override SumType<string, Tuple<uint, uint>> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
            {
                return reader.GetString()!;
            }

            return JsonSerializer.Deserialize(ref reader, LanguageServerJsonContext.Default.TupleUInt32UInt32)!;
        }

        public override void Write(Utf8JsonWriter writer, SumType<string, Tuple<uint, uint>> value, JsonSerializerOptions options)
        {
            if (value.Value is string s)
            {
                writer.WriteStringValue(s);
                return;
            }

            JsonSerializer.Serialize(writer, value.Value, LanguageServerJsonContext.Default.TupleUInt32UInt32);
        }
    }
}
