using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DbdPatchRecap.Api.Hosting.Json;

/// <summary>Horodatages en ISO 8601 UTC à la seconde, suffixe <c>Z</c> (<c>2026-12-01T18:03:30Z</c>), comme le fixe le contrat.</summary>
internal sealed class UtcTimestampConverter : JsonConverter<DateTimeOffset>
{
    private const string Format = "yyyy'-'MM'-'dd'T'HH':'mm':'ss'Z'";

    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetDateTimeOffset();

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.UtcDateTime.ToString(Format, CultureInfo.InvariantCulture));
}
