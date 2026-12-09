using System.Text.RegularExpressions;
using DbdPatchRecap.Domain.Versions;

namespace DbdPatchRecap.Ingestion.Titles;

/// <summary>
/// Drapeau <c>complete</c> d'un patch (parseur-steam.md §2, ADR 0001). Une note est un <b>renvoi</b> si elle pointe vers
/// le forum ou un billet externe et compte moins de 15 lignes de changement, <b>minimale</b> sous 3 lignes.
/// À partir du plancher <c>6.0.1</c>, toute note live est complète sauf un renvoi : les notes minimales de cette période
/// (6.7.2, 7.5.0 hotfix…) sont de vrais petits correctifs. Avant le plancher, une note n'est complète que si elle n'est
/// ni un renvoi ni minimale : c'est la « note manifestement complète » (1.0.2, 3.1.1, 5.1.0…).
/// </summary>
public static partial class Completeness
{
    /// <summary>Plancher de couverture de Steam (ADR 0001) : une règle d'analyse, versionnée avec le parseur.</summary>
    public static readonly GameVersion FloorVersion = new(6, 0, 1);

    private const int StubLineLimit = 15;
    private const int MinimalLineLimit = 3;

    public static bool IsComplete(GameVersion version, string content, int changeLines)
    {
        ArgumentNullException.ThrowIfNull(content);
        var stub = Pointer().IsMatch(content) && changeLines < StubLineLimit;
        var minimal = changeLines < MinimalLineLimit;
        return !stub && (version >= FloorVersion || !minimal);
    }

    [GeneratedRegex(@"full patch notes|patch notes here|kb/patchnotes|for patch notes|see this post|check them all here|full list|dbd\.game/|bit\.ly/|our full blog post|forum\.deadbydaylight\.com/en/kb", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Pointer();
}
