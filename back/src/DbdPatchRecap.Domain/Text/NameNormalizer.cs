using System.Globalization;
using System.Text;

namespace DbdPatchRecap.Domain.Text;

/// <summary>
/// Forme de comparaison des noms d'éléments : sans accents, en minuscules, « &amp; » lu comme le mot « and »
/// (« Barbecue &amp; Chili » = « Barbecue and Chili »), autre ponctuation réduite à une espace. Partagée par la
/// colonne normalisée des éléments, celle des alias et la recherche ; recalculée à chaque chargement du référentiel.
/// </summary>
public static class NameNormalizer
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
}
