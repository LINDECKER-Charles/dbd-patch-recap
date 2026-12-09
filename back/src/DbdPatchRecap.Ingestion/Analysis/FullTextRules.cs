using System.Text.RegularExpressions;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <summary>Le nom désigne un élément à état autre que celui du bloc, du même type si <paramref name="sameKind"/>.</summary>
internal delegate bool OtherElement(string name, bool sameKind);

/// <summary>
/// Texte complet d'un élément (ADR 0006, parseur-steam.md §8.1) : un bloc ne l'enregistre que s'il redonne la description
/// de son seul élément, jamais un journal de modifications. Les lignes qui décident forment aussi l'état : un bloc retenu
/// a toujours un état non vide.
/// </summary>
internal static partial class FullTextRules
{
    private const int MinRestatedLines = 2;
    private const int MaxBareNameWords = 4;

    /// <summary>Lignes de l'état, sans annotations ; vide si le bloc n'est pas un texte complet.</summary>
    /// <param name="announced">Le bloc annonce l'élément (section « New … ») ou sa refonte.</param>
    /// <param name="priorLength">Lignes du dernier état live connu de l'élément, publié avant la note.</param>
    /// <param name="namesOther">Le nom désigne un autre élément à état que celui du bloc.</param>
    public static IReadOnlyList<string> StateOf(IReadOnlyList<LineDraft> lines, bool announced, int? priorLength, OtherElement namesOther)
    {
        var source = Source(lines);
        if (source.Count == 0
            || source.Exists(line => IsChangeLog(line.Clean) || NamesOther(line.Raw, namesOther))
            || !(announced || Restated(source, lines[0].Heading, priorLength)))
        {
            return [];
        }

        return [.. source.Where(line => !line.Omitted && line.Clean.Length > 0).Select(line => line.Clean)];
    }

    /// <summary>
    /// Bloc de mise à jour qui redonne la description, sous le seul nom de l'élément pour les deux derniers cas :
    /// <list type="bullet">
    /// <item>lignes marquées et lignes de contexte mêlées ;</item>
    /// <item>au moins deux lignes toutes marquées (format 2024+), pas moins que le dernier état connu : sans cet état, rien
    /// ne distingue une description entièrement modifiée d'une liste des seules lignes changées (8.2.0 Chemical Trap) ;</item>
    /// <item>des lignes sans marqueur ni vocabulaire de changement (réécriture complète, 6.7.0 Dead Hard).</item>
    /// </list>
    /// </summary>
    private static bool Restated(List<SourceLine> source, bool header, int? priorLength)
    {
        var marked = source.Count(line => line.Marked);
        return (marked > 0 && marked < source.Count)
            || (header && marked == source.Count && marked >= MinRestatedLines && priorLength is { } prior && marked >= prior)
            || (header && marked == 0 && !source.Exists(line => ChangeWording().IsMatch(line.Raw)));
    }

    /// <summary>
    /// Lignes de description, libellé « Reworked: » retiré. Un changement différé (« WILL BE IMPLEMENTED IN BUGFIX PATCH 3 »)
    /// n'est pas encore l'état : sa ligne et la suite de même profondeur ou plus sont écartées. Une ligne « (REMOVED) »
    /// redonne un effet de la description, une ligne sur l'icône ou l'infobulle (« The icon has been updated to reflect
    /// this change », 9.5.0) accompagne la refonte : toutes deux comptent dans la décision, mais l'état ne les garde pas.
    /// </summary>
    private static List<SourceLine> Source(IReadOnlyList<LineDraft> lines)
    {
        var kept = new List<SourceLine>();
        int? deferredDepth = null;
        foreach (var line in lines)
        {
            if (deferredDepth is { } depth && line.Depth >= depth)
            {
                continue;
            }

            deferredDepth = null;
            if (DeltaMarkers.IsDeferred(line.Text))
            {
                deferredDepth = line.Depth;
                continue;
            }

            if (line.Describes)
            {
                var raw = ReworkLabel().Replace(line.Text, string.Empty);
                var clean = DeltaMarkers.WithoutAnnotations(raw);
                kept.Add(new SourceLine(raw, clean, line.Delta, RemovedLine().IsMatch(raw) || PresentationLine().IsMatch(clean)));
            }
        }

        return kept;
    }

    /// <summary>
    /// Ligne qui nomme un autre élément : en préfixe « Nom: … », en préfixe « Nom - … » du même type (« Surge - Demogorgon
    /// perk » sous un perk, 7.4.0 ; « Fog Vial - … » décrit un effet de Best Gift Ever, 10.3.0), ou seule.
    /// </summary>
    private static bool NamesOther(string text, OtherElement namesOther) =>
        LabelPrefix().Match(text) is { Success: true } prefix
            ? namesOther(prefix.Groups["name"].Value, sameKind: !prefix.Groups["colon"].Success)
            : !text.TrimEnd().EndsWith('.')
                && text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= MaxBareNameWords
                && namesOther(text.Trim().TrimEnd(':'), sameKind: false);

    /// <summary>
    /// Ligne de journal, libellé compris (« Added: … », 6.1.0) ou après un préfixe de nom (« Supercharge: Increased … »,
    /// 7.3.0).
    /// </summary>
    private static bool IsChangeLog(string text) =>
        ChangeLine().IsMatch(text) || (LabelPrefix().Match(text) is { Success: true } prefix && ChangeLine().IsMatch(text[prefix.Length..]));

    /// <param name="Raw">Texte d'origine, libellé « Reworked: » retiré.</param>
    /// <param name="Clean">Texte sans annotations : la ligne d'état.</param>
    /// <param name="Marked">Ligne marquée (delta).</param>
    /// <param name="Omitted">Effet retiré ou ligne sur la présentation de l'élément, absents de l'état.</param>
    private sealed record SourceLine(string Raw, string Clean, bool Marked, bool Omitted);

    // Journal de modifications, sur le texte sans annotations, avec ou sans préfixe de nom : verbe de changement en tête
    // (« Reduced … », « Added: … », « Re-added … », « Modified to account for … » 5.7.0, « Now … »), impératif suivi d'une
    // nouvelle valeur (« Increase rarity to Rare » ; « Increase the odds … by 5% » décrit un effet), valeur remplacée dans
    // le texte (« Haste decreased to 8% », « from x2 to x3 », « was 12 », « (50%, instead of 60%) »), ou effet qui change
    // en cours de phrase (« Burst of speed now lasts 3 seconds », « Adrenaline no longer activates if… », 7.7.0).
    [GeneratedRegex(@"^(?:re-?)?(?:increase|decrease|reduce|lower|raise|add|remove|change|update|rework|adjust|revert|buff|nerf)(?:d|ed)\b|^modified\b|^(?:change|update|revert|now|no longer)\b|^(?:increase|decrease|reduce|lower|raise)\b[^.(]*\bto\b|(?<!\b(?:is|are|be|been|being|gets?)\s)\b(?:increased|decreased|reduced|lowered|raised)\s+(?:to|from)\b|\bfrom\s+x?[\d.]+\S*\s+(?:\S+\s+)?to\s+x?[\d.]+|\bwas\s+[\d.]+|\binstead of\s+x?\d|\bnow\s+(?:lasts|activates|applies|grants|has|is|requires|triggers)\b|\bno longer\s+(?:activates|causes|triggers|applies)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChangeLine();

    // Sans marqueur, une ligne qui parle du changement ou de sa propre description n'est pas la description.
    [GeneratedRegex(@"\b(?:now|no longer|anymore|instead of|description|tooltip|reverted|adjusted)\b|^\s*-\s|\((?=[a-z])[^)]*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChangeWording();

    [GeneratedRegex(@"\(removed\)\s*\.?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RemovedLine();

    // Icône, description ou infobulle mise à jour : la présentation change, pas l'effet (« Spine Chill's icon indicates the
    // strength of the Killer's Terror Radius » décrit un effet et reste).
    [GeneratedRegex(@"^(?:the\s+)?(?:perk(?:'s)?\s+)?(?:icon|description|tooltip)s?\b[^.]*\b(?:updated|changed)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PresentationLine();

    [GeneratedRegex(@"^rework(?:ed)?\s*:\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReworkLabel();

    // Préfixe de nom : « Nom: » (famille comprise, « Hex: Ruin: ») ou « Nom - » / « Nom – » entre espaces.
    [GeneratedRegex(@"^(?<name>(?:(?:Hex|Boon|Scourge Hook|Invocation|Teamwork)\s*:\s*)?[A-Z][\w'’&!.\- ]{1,40}?)(?:\s*(?<colon>:)|\s+[-–])\s+(?=\S)", RegexOptions.CultureInvariant)]
    private static partial Regex LabelPrefix();
}
