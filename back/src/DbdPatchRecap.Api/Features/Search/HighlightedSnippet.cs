using System.Text;

namespace DbdPatchRecap.Api.Features.Search;

/// <summary>
/// Extrait brut d'un bloc et ses passages trouvés, à partir de la sortie de <c>ts_headline</c> balisée par
/// deux sentinelles. Les blancs sont réduits à une espace ; les positions sont en unités UTF-16, comme
/// les chaînes JavaScript du front.
/// </summary>
internal static class HighlightedSnippet
{
    public const char StartMarker = '⟦';
    public const char StopMarker = '⟧';

    public static (string Snippet, IReadOnlyList<int[]> Highlights) Parse(string headline)
    {
        ArgumentNullException.ThrowIfNull(headline);
        var text = new StringBuilder(headline.Length);
        var highlights = new List<int[]>();
        var start = -1;
        var pendingSpace = false;
        foreach (var character in headline)
        {
            if (character == StartMarker)
            {
                FlushSpace(text, ref pendingSpace);
                start = text.Length;
            }
            else if (character == StopMarker)
            {
                if (start >= 0 && text.Length > start)
                {
                    highlights.Add([start, text.Length - start]);
                }

                start = -1;
            }
            else if (char.IsWhiteSpace(character))
            {
                pendingSpace = text.Length > 0;
            }
            else
            {
                FlushSpace(text, ref pendingSpace);
                text.Append(character);
            }
        }

        return (text.ToString(), highlights);
    }

    private static void FlushSpace(StringBuilder text, ref bool pendingSpace)
    {
        if (pendingSpace)
        {
            text.Append(' ');
            pendingSpace = false;
        }
    }
}
