using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <summary>
/// Analyse déterministe d'une révision archivée (parseur-steam.md). Le résultat ne dépend que du brut, du référentiel et
/// de ce que <see cref="ParseContext"/> apporte du reste de l'archive.
/// </summary>
public sealed class NoteParser : INoteParser
{
    /// <summary>Version des règles : tout changement de résultat l'incrémente, et la collecte suivante rejoue l'archive.</summary>
    public const int CurrentVersion = 6;

    public int Version => CurrentVersion;

    public ParsedNote Parse(ArchivedNote note, ParseContext context)
    {
        ArgumentNullException.ThrowIfNull(note);
        ArgumentNullException.ThrowIfNull(context);
        if (context.Patches.Count == 0)
        {
            return ParsedNote.Unattached(note.Id, Version);
        }

        var analysis = NoteAnalyzer.Analyze(note.Content, context.Catalog, RoleOf(context.Class), context.LiveStateLengths);
        var live = context.Patches.Single(patch => patch.Primary).Channel == Channel.Live;
        foreach (var block in analysis.Blocks.Where(block => live && block.HasRule(NatureRules.SectionNew)))
        {
            DemoteRepeatedAddition(block, context.IntroducedElements);
        }

        var blocks = analysis.Blocks.Select(ToParsed).ToList();
        var states = analysis.Blocks
            .Where(block => block.FullText)
            .Select(block => new ElementStateSnapshot(block.Own!.Key, block.Ordinal, block.State))
            .ToList();
        var aliases = live
            ? analysis.Blocks
                .SelectMany(block => block.Renames)
                .Distinct()
                .ToList()
            : [];

        return new ParsedNote(
            note.Id,
            Version,
            context.Patches,
            analysis.Sections,
            blocks,
            states,
            Discovered(blocks, states, aliases, context.Catalog))
        {
            Aliases = aliases,
        };
    }

    /// <summary>Éléments qu'un patch live ajoute (section « New … ») : ils ne seront plus un ajout ensuite.</summary>
    public static IEnumerable<string> IntroducedBy(ParsedNote note)
    {
        ArgumentNullException.ThrowIfNull(note);
        return note.Patches.Any(patch => patch.Primary && patch.Channel == Channel.Live)
            ? note.Blocks
                .Where(block => block.Role == BlockRole.Change && block.NatureRules.Contains(NatureRules.SectionNew, StringComparer.Ordinal))
                .SelectMany(block => block.ElementPath.Select(link => link.ElementKey))
            : [];
    }

    private static BlockRole? RoleOf(NoteClass noteClass) => noteClass == NoteClass.PtbToLive ? BlockRole.PtbDelta : null;

    /// <summary>« Ajout » seulement à la première note live où l'élément apparaît sous « New … » (§7.4, piège 10.3.1).</summary>
    private static void DemoteRepeatedAddition(BlockDraft block, IReadOnlySet<string> introduced)
    {
        if (block.Path.Count == 0 || !introduced.Contains(block.Path[^1].ElementKey))
        {
            return;
        }

        var natures = block.Natures.Where(nature => nature != Nature.Addition).ToList();
        block.Natures = natures.Count > 0 ? natures : [Nature.Unclassified];
        block.NatureRules = [.. block.NatureRules.Select(rule => rule == NatureRules.SectionNew ? NatureRules.SectionNewRepeat : rule)];
    }

    private static ParsedBlock ToParsed(BlockDraft block)
    {
        var marked = block.Lines.Exists(line => line.Describes && line.Delta);
        return new ParsedBlock(
            block.Ordinal,
            block.SectionOrdinal,
            block.Role,
            block.Category,
            block.Topic,
            block.Natures,
            block.NatureRules,
            block.NatureSuggestion,
            block.Deferred,
            block.FullText,
            [.. block.Lines.Select((line, index) => new ParsedLine(
                index,
                line.Depth,
                line.Text,
                line.Delta ? LineStatus.Delta : marked ? LineStatus.Context : LineStatus.Unknown,
                line.PreviousValue,
                line.DevNote,
                line.Heading))],
            block.Path,
            block.Mentions);
    }

    /// <summary>Éléments découverts que la note cite, propriétaires découverts compris : la note se suffit à elle-même.</summary>
    private static List<DiscoveredElement> Discovered(
        IReadOnlyList<ParsedBlock> blocks,
        IReadOnlyList<ElementStateSnapshot> states,
        IReadOnlyList<ElementAliasSignal> aliases,
        ElementCatalog catalog)
    {
        var keys = blocks
            .SelectMany(block => block.ElementPath.Concat(block.Mentions))
            .Select(link => link.ElementKey)
            .Concat(states.Select(state => state.ElementKey))
            .Concat(aliases.Select(alias => alias.ElementKey))
            .ToHashSet(StringComparer.Ordinal);
        var found = new Dictionary<string, CatalogEntry>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            var entry = catalog.Find(key);
            while (entry is { Origin: ElementOrigin.Discovered } && found.TryAdd(entry.Key, entry))
            {
                entry = entry.OwnerKey is null ? null : catalog.Find(entry.OwnerKey);
            }
        }

        return [.. found.Values.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => new DiscoveredElement(entry.Key, entry.Kind, entry.Name, entry.Role, entry.OwnerKey))];
    }
}
