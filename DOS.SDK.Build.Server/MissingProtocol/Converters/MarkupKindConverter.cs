using LspTypes;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DOS.SDK.Build.Server.MissingProtocol.Converters
{
    internal sealed class MarkupKindJsonConverter : JsonConverter<MarkupKind>
    {
        public override MarkupKind Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options)
        {
            return reader.GetString() switch
            {
                "plaintext" => MarkupKind.PlainText,
                "markdown" => MarkupKind.Markdown,
                _ => throw new JsonException()
            };
        }

        public override void Write(
            Utf8JsonWriter writer,
            MarkupKind value,
            JsonSerializerOptions options)
        {
            writer.WriteStringValue(value switch
            {
                MarkupKind.PlainText => "plaintext",
                MarkupKind.Markdown => "markdown",
                _ => throw new JsonException()
            });
        }
    }
}
