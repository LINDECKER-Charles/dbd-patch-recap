using System.Text.Json;
using System.Text.Json.Serialization;
using DbdPatchRecap.Domain.Text;

namespace DbdPatchRecap.Api.Hosting.Json;

/// <summary>Énumérations en kebab-case (<c>mid-chapter</c>) par <see cref="EnumText"/>, comme en base.</summary>
internal sealed class KebabCaseEnumConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(KebabCaseEnumConverter<>).MakeGenericType(typeToConvert))!;

    private sealed class KebabCaseEnumConverter<TEnum> : JsonConverter<TEnum>
        where TEnum : struct, Enum
    {
        public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.String && EnumText.TryParse<TEnum>(reader.GetString(), out var value)
                ? value
                : throw new JsonException($"Valeur inattendue pour {typeof(TEnum).Name}.");

        public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
            writer.WriteStringValue(EnumText.ToText(value));
    }
}
