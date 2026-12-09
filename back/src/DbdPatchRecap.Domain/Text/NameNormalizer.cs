using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DbdPatchRecap.Domain.Text;

/// <summary>
/// Forme de comparaison des noms d'éléments : sans accents, en minuscules, « &amp; » lu comme le mot « and »
/// (« Barbecue &amp; Chili » = « Barbecue and Chili »), autre ponctuation réduite à une espace. Partagée par la
/// colonne normalisée des éléments, celle des alias et la recherche ; recalculée à chaque chargement du référentiel.
/// </summary>
public static partial class NameNormalizer
{
    /// <summary>Mot qui remplace l'esperluette.</summary>
    public const string Ampersand = "and";

    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var decomposed = value.Normalize(NormalizationForm.FormKD);
        var builder = new StringBuilder(decomposed.Length);
        var pendingSpace = false;
        foreach (var character in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark)
            {
                continue;
            }

            if (character == '&')
            {
                if (builder.Length > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(Ampersand);
                pendingSpace = true;
            }
            else if (char.IsLetterOrDigit(character))
            {
                if (pendingSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                }

                pendingSpace = false;
                builder.Append(char.ToLowerInvariant(character));
            }
            else
            {
                pendingSpace = true;
            }
        }

        return builder.ToString();
    }

    /// <summary>Nom normalisé sans famille de perk en tête (Hex, Boon, Scourge Hook, Invocation, Teamwork).</summary>
    public static string WithoutPerkFamily(string normalized) => PerkFamilyPrefix().Replace(normalized, string.Empty);

    /// <summary>
    /// Forme lâche d'un nom normalisé : sans famille de perk en tête ni espaces (« Bloodrush » = « Blood Rush »,
    /// « Hangman's Trick » = « Scourge Hook: Hangman's Trick »). Elle ne sert qu'à défaut de correspondance exacte, pour
    /// les écarts d'écriture entre référentiel, notes et noms du jeu.
    /// </summary>
    public static string Loose(string normalized) =>
        WithoutPerkFamily(normalized).Replace(" ", string.Empty, StringComparison.Ordinal);

    [GeneratedRegex(@"^(?:hex|boon|scourge hook|invocation|teamwork) ", RegexOptions.CultureInvariant)]
    private static partial Regex PerkFamilyPrefix();
}
