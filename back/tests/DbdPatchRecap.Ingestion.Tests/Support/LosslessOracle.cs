using System.Text.RegularExpressions;
using DbdPatchRecap.Ingestion.Markup;

namespace DbdPatchRecap.Ingestion.Tests.Support;

/// <summary>
/// Oracles indépendants de la machine à états (parseur-steam.md §4.4) : lignes extraites du brut par
/// expressions régulières, et flux de caractères débarrassé de toute balise.
/// </summary>
internal static partial class LosslessOracle
{
    public static IReadOnlyList<string> Lines(string source)
    {
        var text = HeadingBlock().Replace(source, match => "\n" + match.Groups[2].Value.Replace('\n', ' ') + "\n");
        text = MediaBlock().Replace(text, "\n");
        text = ImageBlock().Replace(text, "\n");
        text = BlockTag().Replace(text, "\n");
        text = InlineTag().Replace(text, string.Empty);
        return [.. text.Split('\n').Select(NoteText.Clean).Where(line => line.Length > 0)];
    }

    public static string CharacterStream(string source)
    {
        var text = ImageBlock().Replace(source, string.Empty);
        text = MediaBlock().Replace(text, string.Empty);
        return Strip(System.Net.WebUtility.HtmlDecode(text));
    }

    /// <summary>Texte de lignes reconstruites, traité comme le brut par <see cref="CharacterStream(string)"/>.</summary>
    public static string CharacterStream(IEnumerable<string> lines) => Strip(string.Concat(lines));

    private static string Strip(string text) => Whitespace().Replace(AnyTag().Replace(text, string.Empty), string.Empty);

    [GeneratedRegex(@"\[(h[1-6])\](.*?)\[/\1\]", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex HeadingBlock();

    [GeneratedRegex(@"\[(previewyoutube|video)[^\]]*\].*?\[/\1\]", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex MediaBlock();

    [GeneratedRegex(@"\[img[^\]]*\].*?\[/img\]", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ImageBlock();

    [GeneratedRegex(@"\[/?(p|h[1-6]|list|olist|\*|hr|table|tr|td|th|quote|code|img)(?:[= ][^\]]*)?\]", RegexOptions.IgnoreCase)]
    private static partial Regex BlockTag();

    [GeneratedRegex(@"\[/?(b|i|u|s|strike|url|spoiler|noparse)(?:[= ][^\]]*)?\]", RegexOptions.IgnoreCase)]
    private static partial Regex InlineTag();

    [GeneratedRegex(@"\[/?[a-zA-Z*][a-zA-Z0-9*]*(?:[= ][^\]]*)?\]")]
    private static partial Regex AnyTag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
