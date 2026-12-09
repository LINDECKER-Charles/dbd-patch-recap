using System.Diagnostics.CodeAnalysis;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Domain.Text;

/// <summary>Clé d'élément <c>{kind}:{slug}</c>, stable et indépendante du nom.</summary>
public static class ElementKey
{
    public static string Of(ElementKind kind, string slug) => $"{EnumText.ToText(kind)}:{slug}";

    public static string SlugOf(string key) =>
        TryParse(key, out _, out var slug) ? slug : throw new FormatException($"Clé d'élément invalide : '{key}'.");

    public static bool TryParse([NotNullWhen(true)] string? key, out ElementKind kind, [NotNullWhen(true)] out string? slug)
    {
        kind = default;
        slug = null;
        var separator = key?.IndexOf(':', StringComparison.Ordinal) ?? -1;
        if (key is null || separator <= 0 || separator == key.Length - 1 || !EnumText.TryParse(key[..separator], out kind))
        {
            return false;
        }

        slug = key[(separator + 1)..];
        return true;
    }
}
