using DbdPatchRecap.Api.Common.Caching;
using DbdPatchRecap.Api.Features.Shared;

namespace DbdPatchRecap.Api.Features.Recap;

/// <summary>
/// Récap d'un intervalle. Le contenu (nouveautés, facettes, items, résumés des correctifs) ne dépend que des
/// patchs couverts : il est mis en cache par (version des données, liste des patchs), si bien que deux
/// bornes qui couvrent les mêmes patchs partagent une entrée. Il est calculé une fois par clé, dans sa
/// propre portée. L'intervalle et la couverture, qui dépendent de la forme de la requête (date ou
/// version), sont recomposés à chaque appel.
/// </summary>
internal sealed class RecapService(ReadCache cache, IServiceScopeFactory scopes, CoverageReader coverage)
{
    public async Task<RecapDto> BuildAsync(ResolvedInterval interval, ReferenceData reference, CancellationToken cancellationToken)
    {
        var patches = interval.Patches;
        var key = new CacheKey(reference.DataVersion, string.Join(',', patches.Select(patch => patch.Id)));
        var cached = await cache.GetOrCreateAsync(key, () => ComputeAsync(patches, reference), recap => recap.Weight, cancellationToken).ConfigureAwait(false);

        var floor = coverage.For(reference);
        return new RecapDto(
            interval.Dto,
            new RecapCoverageDto(floor.FloorVersion, floor.FloorDate, floor.Gaps, floor.FloorDate is { } floorDate && interval.Dates.From < floorDate),
            new RecapTotalsDto(
                patches.Count,
                cached.Content.Changes,
                cached.Content.Elements,
                cached.Content.Perks,
                cached.Content.BugfixCount),
            [.. patches.Select(patch => patch.Summary)],
            cached.Content.NewElements,
            cached.Content.Facets,
            cached.Content.Items,
            cached.Content.Bugfixes,
            cached.GeneratedAt);
    }

    private async Task<CachedRecap> ComputeAsync(IReadOnlyList<PatchEntry> patches, ReferenceData reference)
    {
        await using var scope = scopes.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<RecapContentReader>();
        return await reader.ReadAsync(patches, reference, CancellationToken.None).ConfigureAwait(false);
    }

    private sealed record CacheKey(long DataVersion, string PatchIds);
}
