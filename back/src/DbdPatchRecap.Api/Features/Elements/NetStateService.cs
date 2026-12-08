using DbdPatchRecap.Api.Features.Recap;
using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Persistence;

namespace DbdPatchRecap.Api.Features.Elements;

/// <summary>
/// État net d'un élément sur un intervalle (ADR 0006) : état juste avant le début (dernier texte complet
/// live publié avant <c>from</c>) et état à la fin (dernier publié jusqu'à <c>to</c> inclus, même règle que
/// l'état courant de la fiche bornée à <c>to</c>), diff mot à mot entre les deux. Un texte périmé compte
/// comme absent (<see cref="StateTimeline"/>) ; sans texte d'un côté, ce côté vaut <c>null</c> avec sa
/// raison et l'autre est rendu sans marquage. <c>includePtb</c> ajoute les étapes PTB, comme au récap, et
/// peut dater l'apparition de l'élément d'une PTB (<see cref="IntroducedIn"/>) ; les textes restent live.
/// </summary>
internal sealed class NetStateService(RecapDbContext database, BlockReader blocks, ElementStateReader states, CoverageReader coverage)
{
    public async Task<NetStateDto> BuildAsync(ElementEntry element, ResolvedInterval interval, ReferenceData reference, CancellationToken cancellationToken)
    {
        var timeline = await states.ReadAsync(element.Id, reference, cancellationToken).ConfigureAwait(false);
        var pathBlocks = await ReadPathBlocksAsync(element, interval, reference, cancellationToken).ConfigureAwait(false);
        var before = timeline.Latest(patch => patch.ReleasedOn < interval.Dates.From);
        var after = timeline.Latest(patch => patch.ReleasedOn <= interval.Dates.To);
        var introducedIn = IntroducedIn(element, pathBlocks, before, interval, reference);
        var (beforeSide, afterSide) = Sides(before.State, after.State);

        return new NetStateDto(
            element.Ref,
            interval.Dto,
            beforeSide,
            afterSide,
            before.State is not null ? null : introducedIn is not null ? StateGap.Introduced : before.Gap,
            after.Gap,
            introducedIn?.Ref,
            coverage.For(reference).FloorVersion,
            RecapAssembler.StepsOf(pathBlocks.Where(block => block.TargetElementId == element.Id).Select(block => new RecapBlock(block.Dto, block.Patch.Ref))));
    }

    /// <summary>
    /// Patch d'apparition dans l'intervalle (règle Nouveauté). Avec <c>includePtb</c>, la première apparition
    /// PTB de l'intervalle prime, puisqu'elle ouvre les étapes, s'il n'existe ni texte live avant <c>from</c>
    /// ni rattachement live antérieur à cette PTB (<see cref="ElementEntry.FirstSeen"/>) :
    /// <see cref="ElementEntry.PtbAppearance"/> ne regarde que le canal PTB, et un élément déjà présent en
    /// live n'apparaît pas une seconde fois.
    /// </summary>
    private static PatchEntry? IntroducedIn(ElementEntry element, IReadOnlyList<LoadedBlock> pathBlocks, StateResolution before, ResolvedInterval interval, ReferenceData reference)
    {
        if (interval.IncludePtb
            && before.State is null
            && element.PtbAppearance is { } ptb
            && interval.Dates.Contains(ptb.ReleasedOn)
            && element.FirstSeen?.Order >= ptb.Order)
        {
            return ptb;
        }

        return IntroductionRule.Introduced(pathBlocks, reference).Any(introduced => introduced.Id == element.Id) ? element.LiveAppearance : null;
    }

    private static (NetSideDto? Before, NetSideDto? After) Sides(KnownState? before, KnownState? after)
    {
        if (before is not null && after is not null)
        {
            var diff = WordDiff.Compute(before.Text, after.Text);
            return (new NetSideDto(before.Patch.Ref, diff.Before), new NetSideDto(after.Patch.Ref, diff.After));
        }

        return (Unmarked(before), Unmarked(after));
    }

    private static NetSideDto? Unmarked(KnownState? state) => state is null ? null : new NetSideDto(state.Patch.Ref, WordDiff.Unmarked(state.Text));

    /// <summary>
    /// Blocs <c>change</c> des patchs de l'intervalle qui rattachent l'élément à n'importe quelle place du
    /// chemin : ceux dont il est la cible font les étapes (règle F2), tous servent à la règle Nouveauté.
    /// </summary>
    private async Task<IReadOnlyList<LoadedBlock>> ReadPathBlocksAsync(ElementEntry element, ResolvedInterval interval, ReferenceData reference, CancellationToken cancellationToken)
    {
        var patchIds = interval.Patches.Select(patch => patch.Id).ToList();
        if (patchIds.Count == 0)
        {
            return [];
        }

        var elementId = element.Id;
        return await blocks.ReadAsync(
                database.Eligible().Where(block =>
                    patchIds.Contains(block.PatchId)
                    && block.Role == BlockRole.Change
                    && block.Elements.Any(link => link.ElementId == elementId && link.Link == ElementLinkKind.Path)),
                reference,
                cancellationToken)
            .ConfigureAwait(false);
    }
}
