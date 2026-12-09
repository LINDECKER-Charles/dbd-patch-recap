using DbdPatchRecap.Api.Common.Caching;
using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Persistence;

namespace DbdPatchRecap.Api.Features.Recap;

/// <summary>Contenu mis en cache d'un récap ; <see cref="Weight"/> en unités de <see cref="ReadCache"/>.</summary>
internal sealed record CachedRecap(RecapContent Content, DateTimeOffset GeneratedAt, int Weight);

/// <summary>
/// Lit le contenu d'un récap : blocs <c>change</c> complets des patchs couverts ; correctifs réduits à leur
/// thème et à leurs éléments, sans leurs lignes (ils se chargent à la demande, <c>/api/patches/{id}/bugfixes</c>).
/// Les correctifs passent par le même <see cref="BlockReader"/> que ce groupe : même filtre, même ordre,
/// mêmes rattachements, donc <c>BugfixSummary.keys[i]</c> et <c>categories[i]</c> décrivent son <c>blocks[i]</c>.
/// </summary>
internal sealed class RecapContentReader(RecapDbContext database, BlockReader blocks, TimeProvider timeProvider)
{
    public async Task<CachedRecap> ReadAsync(IReadOnlyList<PatchEntry> patches, ReferenceData reference, CancellationToken cancellationToken)
    {
        if (patches.Count == 0)
        {
            return new CachedRecap(RecapAssembler.Assemble([], [], [], Resolver(reference)), timeProvider.GetUtcNow(), 1);
        }

        var patchIds = patches.Select(patch => patch.Id).ToList();
        var changes = await blocks.ReadAsync(
                database.Eligible().Where(block => patchIds.Contains(block.PatchId) && block.Role == BlockRole.Change),
                reference,
                cancellationToken)
            .ConfigureAwait(false);
        var bugfixes = await blocks.ReadAsync(
                database.Eligible().Where(block => patchIds.Contains(block.PatchId) && block.Role == BlockRole.Bugfix),
                reference,
                cancellationToken,
                withLines: false)
            .ConfigureAwait(false);
        var content = RecapAssembler.Assemble(
            [.. changes.Select(block => new RecapBlock(block.Dto, block.Patch.Ref))],
            [.. bugfixes.Select(block => RecapBugfix.Of(block.Dto, block.Patch.Ref))],
            [.. IntroductionRule.Introduced(changes, reference).Select(element => element.Ref)],
            Resolver(reference));
        return new CachedRecap(content, timeProvider.GetUtcNow(), 1 + changes.Count / ReadCache.BlocksPerUnit);
    }

    private static Func<string, ElementRefDto?> Resolver(ReferenceData reference) => key => reference.ElementByKey(key)?.Ref;
}
