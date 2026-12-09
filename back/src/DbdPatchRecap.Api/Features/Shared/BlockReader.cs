using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>Bloc chargé : sa forme du contrat et ce qu'il faut pour le regrouper.</summary>
internal sealed record LoadedBlock(
    long Id,
    PatchEntry Patch,
    long SourceNoteId,
    DateTimeOffset NotePublishedAt,
    int Ordinal,
    long? SectionId,
    BlockRole? SectionRole,
    Category? SectionCategory,
    IReadOnlyList<long> PathElementIds,
    IReadOnlyList<long> MentionElementIds,
    IReadOnlyList<string> NatureRules,
    ChangeBlockDto Dto)
{
    /// <summary>Élément le plus précis du chemin (règle F2), <c>null</c> pour un bloc sans élément.</summary>
    public long? TargetElementId => PathElementIds.Count == 0 ? null : PathElementIds[^1];
}

/// <summary>
/// Charge des blocs complets en trois requêtes (blocs, lignes, rattachements), quel que soit leur
/// nombre : le filtre est rejoué en sous-requête plutôt que passé en liste d'identifiants.
/// </summary>
internal sealed class BlockReader(RecapDbContext database)
{
    /// <param name="withLines">
    /// Faux : les lignes ne sont pas chargées (<c>Lines</c> vide). Réservé aux comptes, jamais servi : le
    /// résumé des correctifs du récap lit ainsi les mêmes blocs, dans le même ordre et avec les mêmes
    /// rattachements que le groupe chargé à la demande.
    /// </param>
    /// <returns>Blocs dans l'ordre de publication : patch, note, rang dans la note.</returns>
    public async Task<IReadOnlyList<LoadedBlock>> ReadAsync(IQueryable<ChangeBlock> filter, ReferenceData reference, CancellationToken cancellationToken, bool withLines = true)
    {
        var rows = await filter
            .AsNoTracking()
            .Select(block => new BlockRow(
                block.Id,
                block.PatchId,
                block.SourceNoteId,
                block.Ordinal,
                block.Role,
                block.Category,
                block.Topic,
                block.Natures,
                block.NatureRules,
                block.Deferred,
                block.SectionId,
                block.Section == null ? null : block.Section.Path,
                block.Section == null ? null : block.Section.Role,
                block.Section == null ? null : block.Section.Category,
                block.SourceNote!.Source,
                block.SourceNote.ExternalId,
                block.SourceNote.Url,
                block.SourceNote.PublishedAt,
                block.SourceNote.FetchedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return [];
        }

        var lines = (withLines
                ? await (
                        from line in database.ChangeLines.AsNoTracking()
                        join block in filter on line.BlockId equals block.Id
                        select new LineRow(line.BlockId, line.Ordinal, line.Text, line.Depth, line.Status, line.PreviousValue, line.DevNote, line.Heading))
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false)
                : [])
            .ToLookup(line => line.BlockId);
        var links = (await (
                    from link in database.BlockElements.AsNoTracking()
                    join block in filter on link.BlockId equals block.Id
                    select new LinkRow(link.BlockId, link.ElementId, link.Link, link.Position))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .ToLookup(link => link.BlockId);

        return [.. rows
            .Where(row => reference.PatchesById.ContainsKey(row.PatchId))
            .Select(row => ToBlock(row, lines[row.Id], links[row.Id], reference))
            .OrderBy(block => block.Patch.Order)
            .ThenBy(block => block.NotePublishedAt)
            .ThenBy(block => block.SourceNoteId)
            .ThenBy(block => block.Ordinal)];
    }

    private static LoadedBlock ToBlock(BlockRow row, IEnumerable<LineRow> lines, IEnumerable<LinkRow> links, ReferenceData reference)
    {
        var patch = reference.PatchesById[row.PatchId];
        var known = links.Where(link => reference.ElementsById.ContainsKey(link.ElementId)).ToList();
        var path = OrderedIds(known, ElementLinkKind.Path);
        var mentions = OrderedIds(known, ElementLinkKind.Mention).Except(path).ToList();
        var dto = new ChangeBlockDto(
            $"{row.NoteExternalId}-{row.Ordinal}",
            row.Role,
            row.Category,
            row.Topic,
            row.Natures.Count == 0 ? [Nature.Unclassified] : [.. row.Natures.Distinct()],
            [.. path.Select(id => reference.ElementsById[id].Ref)],
            [.. mentions.Select(id => reference.ElementsById[id].Ref)],
            row.Deferred,
            [.. lines.OrderBy(line => line.Ordinal).Select(line => new ChangeLineDto(line.Text, line.Depth, line.Status, line.PreviousValue, line.DevNote, line.Heading))],
            new SourceRefDto(
                patch.Slug,
                patch.Version,
                row.NoteExternalId,
                row.SectionPath ?? [],
                row.NoteUrl,
                row.NoteSource,
                row.NotePublishedAt,
                row.NoteFetchedAt,
                // Aucune vérification de disponibilité n'est stockée : une note sans URL n'est lisible qu'en copie archivée.
                Online: row.NoteUrl is not null));
        return new LoadedBlock(row.Id, patch, row.SourceNoteId, row.NotePublishedAt, row.Ordinal, row.SectionId, row.SectionRole, row.SectionCategory, path, mentions, row.NatureRules, dto);
    }

    private static List<long> OrderedIds(IEnumerable<LinkRow> links, ElementLinkKind kind) =>
        [.. links.Where(link => link.Link == kind).OrderBy(link => link.Position).Select(link => link.ElementId).Distinct()];

    private sealed record BlockRow(
        long Id,
        long PatchId,
        long SourceNoteId,
        int Ordinal,
        BlockRole Role,
        Category Category,
        Category? Topic,
        List<Nature> Natures,
        List<string> NatureRules,
        bool Deferred,
        long? SectionId,
        List<string>? SectionPath,
        BlockRole? SectionRole,
        Category? SectionCategory,
        SourceKind NoteSource,
        string NoteExternalId,
        string? NoteUrl,
        DateTimeOffset NotePublishedAt,
        DateTimeOffset NoteFetchedAt);

    private sealed record LineRow(long BlockId, int Ordinal, string Text, int Depth, LineStatus Status, string? PreviousValue, bool DevNote, bool Heading);

    private sealed record LinkRow(long BlockId, long ElementId, ElementLinkKind Link, int Position);
}
