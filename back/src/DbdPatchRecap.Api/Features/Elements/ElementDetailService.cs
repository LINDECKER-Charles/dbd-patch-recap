using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Api.Features.Elements;

/// <summary>
/// Fiche d'un élément. L'historique reprend, tous canaux confondus, les blocs qui le rattachent
/// structurellement à n'importe quelle place de leur chemin (la fiche d'un tueur montre aussi les
/// changements de son pouvoir et de ses add-ons, chaque bloc portant son chemin) ; les correctifs qui le
/// citent seulement vont dans <c>mentions</c>. L'état courant est le dernier texte complet live, s'il
/// n'est pas périmé (<see cref="StateTimeline"/>).
/// </summary>
internal sealed class ElementDetailService(
    RecapDbContext database,
    BlockReader blocks,
    ElementStateReader states,
    CoverageReader coverage,
    ImageRefFactory images)
{
    public async Task<ElementDetailDto> BuildAsync(ElementEntry element, ReferenceData reference, CancellationToken cancellationToken)
    {
        var details = await database.Elements
            .AsNoTracking()
            .Where(stored => stored.Id == element.Id)
            .Select(stored => new { stored.ReleaseDate, stored.SummaryEn, stored.SummaryFr })
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);
        var aliases = await database.ElementAliases
            .AsNoTracking()
            .Where(alias => alias.ElementId == element.Id && (alias.UntilPatchId != null || alias.Source == AliasSource.Discovered))
            .Select(alias => new { alias.Alias, alias.UntilPatchId })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var timeline = await states.ReadAsync(element.Id, reference, cancellationToken).ConfigureAwait(false);
        var history = await ReadHistoryAsync(element, reference, cancellationToken).ConfigureAwait(false);
        var owner = element.OwnerId is { } ownerId ? reference.ElementsById.GetValueOrDefault(ownerId) : null;
        var current = timeline.Latest(_ => true);

        return new ElementDetailDto(
            element.Ref,
            owner?.Ref,
            [.. reference.ChildrenOf(element.Id)
                .GroupBy(child => child.Kind)
                .OrderBy(group => group.Key)
                .Select(group => new ElementChildrenDto(
                    group.Key,
                    [.. group.OrderBy(child => child.Name, StringComparer.OrdinalIgnoreCase).ThenBy(child => child.Key, StringComparer.Ordinal).Select(child => child.Ref)]))],
            [.. aliases
                .Select(alias => (alias.Alias, Until: alias.UntilPatchId is { } until ? reference.PatchesById.GetValueOrDefault(until) : null))
                .OrderBy(alias => alias.Until?.Order ?? int.MaxValue)
                .ThenBy(alias => alias.Alias, StringComparer.OrdinalIgnoreCase)
                .Select(alias => new ElementAliasDto(alias.Alias, alias.Until?.Ref))],
            element.FirstSeen?.Ref,
            details.ReleaseDate,
            new OfficialSummaryDto(details.SummaryEn, details.SummaryFr),
            current.State is { } state ? new ElementStateDto(state.Patch.Ref, state.Lines) : null,
            current.Gap,
            coverage.For(reference).FloorVersion,
            new ElementMediaDto(
                images.Create(element.Media.Portrait),
                images.Create(element.Media.Render),
                images.Create(element.Media.Background),
                [.. element.Media.Views.Select(images.Create).OfType<ImageRefDto>()]),
            history);
    }

    private async Task<List<HistoryEntryDto>> ReadHistoryAsync(ElementEntry element, ReferenceData reference, CancellationToken cancellationToken)
    {
        var elementId = element.Id;
        var loaded = await blocks.ReadAsync(
                database.Eligible().Where(block =>
                    !BlockQueries.HistoryExcludedRoles.Contains(block.Role)
                    && block.Elements.Any(link => link.ElementId == elementId)),
                reference,
                cancellationToken)
            .ConfigureAwait(false);

        return [.. loaded
            .GroupBy(block => block.Patch)
            .OrderByDescending(group => group.Key.Order)
            .Select(group =>
            {
                var structural = group.Where(block => block.PathElementIds.Contains(elementId)).Select(block => block.Dto).ToList();
                return new HistoryEntryDto(
                    group.Key.Ref,
                    [.. structural.SelectMany(block => block.Natures).Distinct()],
                    structural,
                    [.. group.Where(block => !block.PathElementIds.Contains(elementId)).Select(block => block.Dto)]);
            })];
    }
}
