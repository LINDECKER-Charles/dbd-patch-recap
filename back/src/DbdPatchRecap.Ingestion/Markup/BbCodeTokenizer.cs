using System.Text.RegularExpressions;

namespace DbdPatchRecap.Ingestion.Markup;

internal enum TokenKind
{
    Text,
    Open,
    Close,
}

/// <param name="Value">Texte brut, ou nom de balise en minuscules.</param>
/// <param name="Attribute">Attribut d'une balise ouvrante (<c>[url=…]</c>, <c>[img src="…"]</c>), vide sinon.</param>
internal readonly record struct BbToken(TokenKind Kind, string Value, string Attribute);

/// <summary>
/// Découpage du BBCode Steam (parseur-steam.md §4.1). Seules les balises listées sont reconnues :
/// tout autre crochet (<c>[NEW]</c>, <c>[EDITED]</c>) reste du texte.
/// </summary>
internal static partial class BbCodeTokenizer
{
    public static IEnumerable<BbToken> Tokenize(string source)
    {
        var position = 0;
        foreach (Match match in TagPattern().Matches(source))
        {
            if (match.Index > position)
            {
                yield return new BbToken(TokenKind.Text, source[position..match.Index], string.Empty);
            }

            var kind = match.Groups["close"].Length > 0 ? TokenKind.Close : TokenKind.Open;
            var attribute = match.Groups["attr"].Value.TrimStart('=', ' ').Trim();
            yield return new BbToken(kind, match.Groups["name"].Value.ToLowerInvariant(), attribute);
            position = match.Index + match.Length;
        }

        if (position < source.Length)
        {
            yield return new BbToken(TokenKind.Text, source[position..], string.Empty);
        }
    }

    [GeneratedRegex(
        @"\[(?<close>/?)(?<name>p|h[1-6]|b|i|u|s|strike|list|olist|\*|url|img|hr|table|tr|td|th|quote|code|noparse|spoiler|previewyoutube|video)(?<attr>(?:=|\s)[^\]]*)?\]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();
}
