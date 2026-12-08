using System.Net;
using System.Text.RegularExpressions;

namespace DbdPatchRecap.Ingestion.Markup;

/// <summary>Normalisation du texte d'une ligne : entités décodées, espaces fusionnés. Jamais de réécriture.</summary>
internal static partial class NoteText
{
    public static string Clean(string raw)
    {
        var decoded = WebUtility.HtmlDecode(raw).Replace(' ', ' ');
        return Whitespace().Replace(decoded, " ").Trim();
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();
}
