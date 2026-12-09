using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Api.Features.Patches;

/// <summary>Détail d'un patch : notes (principale d'abord), voisins du même canal, sections dans l'ordre des notes, tous rôles ; correctifs seuls à la demande.</summary>
internal sealed class PatchDetailService(RecapDbContext database, BlockReader blocks)
{
    public async Task<PatchDetailDto> BuildAsync(PatchEntry patch, ReferenceData reference, CancellationToken cancellationToken)
    {
        var notes = await database.PatchNotes
            .AsNoTracking()
            .Where(link => link.PatchId == patch.Id && link.SourceNote!.SupersededById == null)
            .Select(link => new NoteRow(
                link.SourceNoteId,
                link.Kind,
                link.SourceNote!.ExternalId,
                link.SourceNote.Title,
                link.SourceNote.Url,
                link.SourceNote.Source,
                link.SourceNote.PublishedAt,
                link.SourceNote.FetchedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var orderedNotes = notes.OrderBy(note => note.Kind).ThenBy(note => note.PublishedAt).ThenBy(note => note.Id).ToList();
        var noteRank = orderedNotes.Select((note, rank) => (note.Id, rank)).ToDictionary(pair => pair.Id, pair => pair.rank);

        var loaded = await blocks.ReadAsync(database.Current().Where(block => block.PatchId == patch.Id), reference, cancellationToken).ConfigureAwait(false);
        var sections = GroupSections([.. loaded.OrderBy(block => noteRank.GetValueOrDefault(block.SourceNoteId, int.MaxValue)).ThenBy(block => block.Ordinal)]);
        var sameChannel = reference.Patches.Where(other => other.Channel == patch.Channel).ToList();
        var index = sameChannel.IndexOf(patch);

        return new PatchDetailDto(
            patch.Summary,
            [.. orderedNotes.Select(note => new SourceNoteRefDto(note.ExternalId, note.Kind, note.Title, note.Url, note.Source, note.PublishedAt, note.FetchedAt, note.Url is not null))],
            index > 0 ? sameChannel[index - 1].Ref : null,
            index >= 0 && index < sameChannel.Count - 1 ? sameChannel[index + 1].Ref : null,
            sections);
    }

    /// <summary>Correctifs du patch (rôle <c>bugfix</c>), dans l'ordre des notes, hors annonces PTB-to-Live comme au récap.</summary>
    public async Task<BugfixGroupDto> BuildBugfixesAsync(PatchEntry patch, ReferenceData reference, CancellationToken cancellationToken)
    {
        var loaded = await blocks.ReadAsync(
                database.Eligible().Where(block => block.PatchId == patch.Id && block.Role == BlockRole.Bugfix),
                reference,
                cancellationToken)
            .ConfigureAwait(false);
        return new BugfixGroupDto(
            patch.Ref,
            BugfixTally.Topics(loaded.Select(block => (BugfixTally.TopicOf(block.Dto.Topic, block.Dto.Category), 1))),
            [.. loaded.Select(block => block.Dto)]);
    }

    /// <summary>
    /// Blocs consécutifs d'une même section ; un bloc hors section (paragraphe de tête) forme une
    /// section sans titre avec ses voisins de même rôle et de même catégorie.
    /// </summary>
    private static List<PatchSectionDto> GroupSections(List<LoadedBlock> ordered)
    {
        var sections = new List<PatchSectionDto>();
        var start = 0;
        for (var index = 1; index <= ordered.Count; index++)
        {
            if (index < ordered.Count && SameSection(ordered[start], ordered[index]))
            {
                continue;
            }

            if (start < ordered.Count)
            {
                var first = ordered[start];
                sections.Add(new PatchSectionDto(
                    first.Dto.Source.SectionPath,
                    first.SectionRole ?? first.Dto.Role,
                    first.SectionCategory ?? first.Dto.Category,
                    [.. ordered.Skip(start).Take(index - start).Select(block => block.Dto)]));
            }

            start = index;
        }

        return sections;
    }

    private static bool SameSection(LoadedBlock left, LoadedBlock right) =>
        left.SourceNoteId == right.SourceNoteId
        && left.SectionId == right.SectionId
        && (left.SectionId is not null || (left.Dto.Role == right.Dto.Role && left.Dto.Category == right.Dto.Category));

    private sealed record NoteRow(
        long Id,
        NoteKind Kind,
        string ExternalId,
        string Title,
        string? Url,
        SourceKind Source,
        DateTimeOffset PublishedAt,
        DateTimeOffset FetchedAt);
}
