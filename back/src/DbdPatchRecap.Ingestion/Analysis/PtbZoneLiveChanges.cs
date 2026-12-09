using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <summary>
/// Changements live rangés dans la zone PTB d'une note live (parseur-steam.md §5.6) : passe du rejeu complet, après
/// l'analyse de toutes les notes, indépendante de leur ordre. Un bloc <see cref="BlockRole.PtbDelta"/> ne corrige une
/// valeur de PTB que si la PTB de même version a touché son élément ; sinon la valeur d'avant est celle du live
/// précédent, et le bloc est un changement live : il devient <see cref="BlockRole.Change"/>, nature non classée, règle
/// <see cref="Rule"/>.
/// </summary>
/// <remarks>
/// Précision avant rappel : la famille d'un élément (lui et ses propriétaires) compte, car la PTB rattache souvent ses
/// changements au killer sans résoudre l'add-on ; un élément introduit par la version (section « New … ») n'a pas de
/// live précédent ; un élément que le corps de la note live change déjà n'est pas repris. Sans note PTB de même
/// version, rien ne change. Les correctifs de la zone (<see cref="BlockRole.PtbFix"/>) restent des correctifs de PTB :
/// un bug n'est pas annoncé comme un changement, son absence de la PTB ne prouve rien.
/// </remarks>
internal static class PtbZoneLiveChanges
{
    /// <summary>Règle tracée dans <see cref="ParsedBlock.NatureRules"/> d'un bloc basculé.</summary>
    public const string Rule = "ptb_zone_live";

    public static IReadOnlyList<NoteOutcome> Apply(IReadOnlyList<NoteOutcome> outcomes, ElementCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(outcomes);
        ArgumentNullException.ThrowIfNull(catalog);

        var touchedByPtb = new Dictionary<GameVersion, HashSet<string>>();
        foreach (var parsed in outcomes.Select(outcome => outcome.Parsed).OfType<ParsedNote>())
        {
            if (Primary(parsed) is { Channel: Channel.Ptb } ptb)
            {
                var touched = touchedByPtb.TryGetValue(ptb.Version, out var known) ? known : touchedByPtb[ptb.Version] = new(StringComparer.Ordinal);
                touched.UnionWith(Touched(parsed, catalog));
            }
        }

        return
        [
            .. outcomes.Select(outcome =>
                outcome.Parsed is { } parsed
                && Primary(parsed) is { Channel: Channel.Live, NoteKind: not NoteKind.PtbToLive } live
                && touchedByPtb.TryGetValue(live.Version, out var touched)
                    ? outcome with { Parsed = Review(parsed, touched, catalog) }
                    : outcome),
        ];
    }

    private static ParsedNote Review(ParsedNote note, HashSet<string> touchedByPtb, ElementCatalog catalog)
    {
        var excluded = new HashSet<string>(touchedByPtb, StringComparer.Ordinal);
        excluded.UnionWith(Introduced(note));
        var changedByBody = note.Blocks
            .Where(block => block.Role == BlockRole.Change)
            .SelectMany(block => block.ElementPath.Select(link => link.ElementKey))
            .ToHashSet(StringComparer.Ordinal);

        var reviewed = note.Blocks
            .Select(block => block.Role == BlockRole.PtbDelta
                && block.ElementPath.Count > 0
                && !changedByBody.Contains(block.ElementPath[^1].ElementKey)
                && !Family(block.ElementPath, catalog).Overlaps(excluded)
                    ? block with { Role = BlockRole.Change, Natures = [Nature.Unclassified], NatureRules = [Rule] }
                    : block)
            .ToList();
        return reviewed.SequenceEqual(note.Blocks) ? note : note with { Blocks = reviewed };
    }

    /// <summary>Éléments que la PTB a touchés : familles des chemins de ses changements, et contenu qu'elle introduit.</summary>
    private static IEnumerable<string> Touched(ParsedNote ptb, ElementCatalog catalog) =>
        ptb.Blocks
            .Where(block => block.Role == BlockRole.Change)
            .SelectMany(block => Family(block.ElementPath, catalog))
            .Concat(Introduced(ptb));

    /// <summary>Contenu introduit par la note (section « New … ») : chemins et mentions de ses blocs d'ajout.</summary>
    private static IEnumerable<string> Introduced(ParsedNote note) =>
        note.Blocks
            .Where(block => block.Role == BlockRole.Change && block.NatureRules.Contains(NatureRules.SectionNew, StringComparer.Ordinal))
            .SelectMany(block => block.ElementPath.Concat(block.Mentions))
            .Select(link => link.ElementKey);

    /// <summary>Éléments du chemin et leurs propriétaires successifs dans le référentiel.</summary>
    private static HashSet<string> Family(IReadOnlyList<ElementLink> path, ElementCatalog catalog)
    {
        var family = new HashSet<string>(StringComparer.Ordinal);
        foreach (var link in path)
        {
            for (var key = link.ElementKey; key is not null && family.Add(key);)
            {
                key = catalog.Find(key)?.OwnerKey;
            }
        }

        return family;
    }

    private static ParsedPatch? Primary(ParsedNote note) => note.Patches.SingleOrDefault(patch => patch.Primary);
}
