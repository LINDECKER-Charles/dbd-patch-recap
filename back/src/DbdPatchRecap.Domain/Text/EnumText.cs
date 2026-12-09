using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace DbdPatchRecap.Domain.Text;

/// <summary>
/// Représentation texte stable des énumérations, en kebab-case (<c>MidChapter</c> ↔ <c>mid-chapter</c>).
/// Seule source de la conversion : la base et le JSON de l'API passent tous deux par ici.
/// </summary>
public static class EnumText
{
    public static string ToText<TEnum>(TEnum value)
        where TEnum : struct, Enum =>
        Cache<TEnum>.ToText.TryGetValue(value, out var text)
            ? text
            : throw new ArgumentOutOfRangeException(nameof(value), value, $"Valeur hors de l'énumération {typeof(TEnum).Name}.");

    public static TEnum Parse<TEnum>(string text)
        where TEnum : struct, Enum =>
        TryParse<TEnum>(text, out var value)
            ? value
            : throw new FormatException($"'{text}' n'est pas une valeur de {typeof(TEnum).Name}.");

    public static bool TryParse<TEnum>([NotNullWhen(true)] string? text, out TEnum value)
        where TEnum : struct, Enum
    {
        if (text is not null && Cache<TEnum>.FromText.TryGetValue(text, out value))
        {
            return true;
        }

        value = default;
        return false;
    }

    public static IReadOnlyList<string> Values<TEnum>()
        where TEnum : struct, Enum => Cache<TEnum>.Ordered;

    internal static string ToKebabCase(string pascalCase)
    {
        var builder = new StringBuilder(pascalCase.Length + 4);
        for (var index = 0; index < pascalCase.Length; index++)
        {
            var character = pascalCase[index];
            if (char.IsUpper(character) && index > 0)
            {
                builder.Append('-');
            }

            builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString();
    }

    private static class Cache<TEnum>
        where TEnum : struct, Enum
    {
        public static readonly FrozenDictionary<TEnum, string> ToText =
            Enum.GetValues<TEnum>().ToFrozenDictionary(value => value, value => ToKebabCase(value.ToString()));

        public static readonly FrozenDictionary<string, TEnum> FromText =
            ToText.ToFrozenDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

        public static readonly IReadOnlyList<string> Ordered = [.. Enum.GetValues<TEnum>().Select(value => ToText[value])];
    }
}
