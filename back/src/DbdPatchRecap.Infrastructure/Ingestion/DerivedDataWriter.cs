using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Infrastructure.Persistence;
using DbdPatchRecap.Ingestion.Model;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Infrastructure.Ingestion;

/// <summary>Écrit les données dérivées d'une note dans la transaction ouverte par l'appelant.</summary>
internal sealed class DerivedDataWriter(RecapDbContext database, DateTimeOffset parsedAt)
{
    public async Task ReplaceAsync(ParsedNote note, CancellationToken cancellationToken)
    {
        // Lignes, rattachements et états partent en cascade avec les blocs.
        await database.ChangeBlocks.Where(block => block.SourceNoteId == note.SourceNoteId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await database.Sections.Where(section => section.SourceNoteId == note.SourceNoteId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await database.PatchNotes.Where(link => link.SourceNoteId == note.SourceNoteId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        if (note.Patches.Count == 0)
        {
            return;
        }

        var primary = await LinkPatchesAsync(note, cancellationToken).ConfigureAwait(false);
        var elements = await ResolveElementsAsync(note, cancellationToken).ConfigureAwait(false);
        var sections = AddSections(note, primary);
        var blocks = AddBlocks(note, primary, sections, elements);
        AddStates(note, primary, blocks, elements);
        await AddAliasesAsync(note, primary, elements, cancellationToken).ConfigureAwait(false);
        await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<Patch> LinkPatchesAsync(ParsedNote note, CancellationToken cancellationToken)
    {
        Patch? primary = null;
        foreach (var parsed in note.Patches)
        {
            var version = parsed.Version.ToString();
            var patch = await database.Patches
                .SingleOrDefaultAsync(stored => stored.Version == version && stored.Channel == parsed.Channel, cancellationToken)
                .ConfigureAwait(false);
            if (patch is null)
            {
                patch = new Patch { Slug = PatchSlug.For(parsed.Version, parsed.Channel), Version = version, VersionSort = parsed.Version.SortKey, Channel = parsed.Channel };
                database.Patches.Add(patch);
                ApplyMetadata(patch, parsed);
            }
            else if (parsed.NoteKind == NoteKind.Main)
            {
                ApplyMetadata(patch, parsed);
            }

            patch.ParserVersion = note.ParserVersion;
            patch.ParsedAt = parsedAt;
            database.PatchNotes.Add(new PatchNote { Patch = patch, SourceNoteId = note.SourceNoteId, Kind = parsed.NoteKind });
            primary = parsed.Primary ? patch : primary;
        }

        await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return primary!;
    }

    private static void ApplyMetadata(Patch patch, ParsedPatch parsed)
    {
        patch.Type = parsed.Type;
        patch.Name = parsed.Name;
        patch.ChapterNumber = parsed.ChapterNumber;
        patch.ReleasedOn = parsed.ReleasedOn;
        patch.Complete = parsed.Complete;
    }

    private async Task<Dictionary<string, Element>> ResolveElementsAsync(ParsedNote note, CancellationToken cancellationToken)
    {
        var referenced = note.Blocks
            .SelectMany(block => block.ElementPath.Concat(block.Mentions))
            .Select(link => link.ElementKey)
            .Concat(note.ElementStates.Select(state => state.ElementKey))
            .Concat(note.Aliases.Select(alias => alias.ElementKey))
            .Concat(note.DiscoveredElements.Select(element => element.Key))
            .Concat(note.DiscoveredElements.Where(element => element.OwnerKey is not null).Select(element => element.OwnerKey!))
            .ToHashSet(StringComparer.Ordinal);

        var known = await database.Elements
            .Where(element => referenced.Contains(element.Key))
            .ToDictionaryAsync(element => element.Key, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);

        // Un élément découvert est un résultat d'analyse : créé s'il manque, sinon remis à ce que l'analyse en dit.
        var discoveries = new List<(DiscoveredElement Discovered, Element Element)>();
        foreach (var discovered in note.DiscoveredElements.DistinctBy(discovered => discovered.Key))
        {
            if (!known.TryGetValue(discovered.Key, out var element))
            {
                element = new Element
                {
                    Key = discovered.Key,
                    Kind = discovered.Kind,
                    Slug = ElementKey.SlugOf(discovered.Key),
                    Name = discovered.Name,
                    NormalizedName = NameNormalizer.Normalize(discovered.Name),
                    Origin = ElementOrigin.Discovered,
                };
                database.Elements.Add(element);
                known.Add(element.Key, element);
            }
            else if (element.Origin != ElementOrigin.Discovered)
            {
                continue;
            }

            element.Name = discovered.Name;
            element.NormalizedName = NameNormalizer.Normalize(discovered.Name);
            element.Role = discovered.Role;
            discoveries.Add((discovered, element));
        }

        var missing = referenced.Where(key => !known.ContainsKey(key)).Order(StringComparer.Ordinal).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"Note {note.SourceNoteId} : éléments inconnus du référentiel {string.Join(", ", missing)}.");
        }

        foreach (var (discovered, element) in discoveries)
        {
            element.Owner = discovered.OwnerKey is null ? null : known[discovered.OwnerKey];
        }

        return known;
    }

    private Dictionary<int, Section> AddSections(ParsedNote note, Patch primary)
    {
        var sections = note.Sections.ToDictionary(
            parsed => parsed.Ordinal,
            parsed => new Section
            {
                Patch = primary,
                SourceNoteId = note.SourceNoteId,
                Ordinal = parsed.Ordinal,
                Label = parsed.Label,
                Path = [.. parsed.Path],
                Role = parsed.Role,
                Category = parsed.Category,
                Topic = parsed.Topic,
            });

        foreach (var parsed in note.Sections)
        {
            sections[parsed.Ordinal].Parent = parsed.ParentOrdinal is { } parent ? sections[parent] : null;
        }

        database.Sections.AddRange(sections.Values);
        return sections;
    }

    private Dictionary<int, ChangeBlock> AddBlocks(ParsedNote note, Patch primary, Dictionary<int, Section> sections, Dictionary<string, Element> elements)
    {
        var blocks = new Dictionary<int, ChangeBlock>(note.Blocks.Count);
        foreach (var parsed in note.Blocks)
        {
            var block = new ChangeBlock
            {
                Patch = primary,
                SourceNoteId = note.SourceNoteId,
                Section = parsed.SectionOrdinal is { } section ? sections[section] : null,
                Ordinal = parsed.Ordinal,
                Role = parsed.Role,
                Category = parsed.Category,
                Topic = parsed.Topic,
                Natures = [.. parsed.Natures.Distinct()],
                NatureRules = [.. parsed.NatureRules],
                NatureSuggestion = parsed.NatureSuggestion,
                Deferred = parsed.Deferred,
                FullText = parsed.FullText,
                SearchText = string.Join('\n', parsed.Lines.Select(line => line.Text)),
                Lines = [.. parsed.Lines.Select(ToLine)],
            };
            block.Elements.AddRange(Links(parsed.ElementPath, ElementLinkKind.Path, elements));
            block.Elements.AddRange(Links(parsed.Mentions.DistinctBy(link => link.ElementKey), ElementLinkKind.Mention, elements));
            blocks.Add(parsed.Ordinal, block);
        }

        database.ChangeBlocks.AddRange(blocks.Values);
        return blocks;
    }

    private static IEnumerable<BlockElement> Links(IEnumerable<ElementLink> links, ElementLinkKind kind, Dictionary<string, Element> elements) =>
        links.Select((link, position) => new BlockElement { Element = elements[link.ElementKey], Link = kind, Position = position, Rule = link.Rule });

    private static ChangeLine ToLine(ParsedLine line) =>
        new()
        {
            Ordinal = line.Ordinal,
            Depth = line.Depth,
            Text = line.Text,
            Status = line.Status,
            PreviousValue = line.PreviousValue,
            DevNote = line.DevNote,
            Heading = line.Heading,
        };

    private void AddStates(ParsedNote note, Patch primary, Dictionary<int, ChangeBlock> blocks, Dictionary<string, Element> elements) =>
        database.ElementStates.AddRange(note.ElementStates
            .DistinctBy(state => (state.ElementKey, state.BlockOrdinal))
            .Select(state => new ElementState
            {
                Element = elements[state.ElementKey],
                Patch = primary,
                Block = blocks[state.BlockOrdinal],
                Lines = [.. state.Lines],
            }));

    /// <summary>
    /// Ancien nom relevé par un renommage : alias daté du dernier patch live antérieur, où ce nom avait encore cours. Un
    /// alias déjà connu, du référentiel ou relevé plus tôt, est laissé tel quel ; un nom français homonyme devient cet
    /// ancien nom. Le rejeu complet efface d'abord les alias relevés
    /// (<see cref="EfIngestionStore.ReplaceArchiveDerivedAsync"/>) pour les recalculer tous.
    /// </summary>
    private async Task AddAliasesAsync(ParsedNote note, Patch primary, Dictionary<string, Element> elements, CancellationToken cancellationToken)
    {
        foreach (var signal in note.Aliases.DistinctBy(signal => (signal.ElementKey, NameNormalizer.Normalize(signal.Alias))))
        {
            var element = elements[signal.ElementKey];
            var normalized = NameNormalizer.Normalize(signal.Alias);
            if (normalized.Length == 0 || normalized == element.NormalizedName)
            {
                continue;
            }

            var known = element.Id == 0
                ? null
                : await database.ElementAliases
                    .FirstOrDefaultAsync(alias => alias.ElementId == element.Id && alias.Normalized == normalized, cancellationToken)
                    .ConfigureAwait(false);
            if (known is not null && known.Source != AliasSource.French)
            {
                continue;
            }

            var until = await database.Patches
                .Where(patch => patch.Channel == Channel.Live && patch.VersionSort < primary.VersionSort)
                .OrderByDescending(patch => patch.VersionSort)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
            if (known is not null)
            {
                // Un ancien nom homonyme du nom français : il prend la ligne (fiche, ancien slug) ; seed-catalog n'y
                // remet pas de nom français tant qu'il existe.
                known.Alias = signal.Alias;
                known.UntilPatch = until;
                known.Source = AliasSource.Discovered;
                continue;
            }

            database.ElementAliases.Add(new ElementAlias
            {
                Element = element,
                Alias = signal.Alias,
                Normalized = normalized,
                UntilPatch = until,
                Source = AliasSource.Discovered,
            });
        }
    }
}
