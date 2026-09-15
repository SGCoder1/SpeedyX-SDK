using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DOS.SDK.Build.Server.MissingProtocol.Converters
{
    internal class EnumValueCamelCaseConverter<TEnum> : JsonConverter<TEnum> where TEnum : struct, Enum
    {
        public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return Enum.Parse<TEnum>(reader.GetString()!, true);
        }

        public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(JsonNamingPolicy.CamelCase.ConvertName(value.ToString()));
        }
    }
}
