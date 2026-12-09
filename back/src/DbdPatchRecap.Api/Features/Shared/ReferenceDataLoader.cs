using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>
/// Construit <see cref="ReferenceData"/> en quatre requêtes. Un élément « apparaît » dans un patch
/// d'un canal (règle Nouveauté de docs/api.md) quand ce patch est le premier du canal à le rattacher
/// structurellement et qu'il y figure, à n'importe quelle position du chemin, dans un bloc d'apparition
/// (<see cref="IntroductionRule.Introduces"/> : ajout posé sous un titre « New … » par l'ingestion) ; le
/// killer ou le survivant d'un chapitre apparaît avec ses compétences. Ainsi un perk republié sous
/// « New Survivor Perks » par un correctif n'est pas nouveau une seconde fois, et un élément ancien dont
/// le premier rattachement couvert est un ajustement, ou un ajout décidé sur le seul verbe de la ligne
/// (« Added new chase music to The Ghost Face », « Added blood to Prestige hair »), ne l'est jamais.
/// Même règle sur les deux canaux : <see cref="ElementEntry.LiveAppearance"/> alimente
/// <c>PatchSummary.newContent</c> des patchs live, et le récap et l'état net le lisent par
/// <see cref="IntroductionRule"/> ; <see cref="ElementEntry.PtbAppearance"/> alimente celui des PTB et
/// <c>introducedIn</c> avec <c>includePtb</c>.
/// </summary>
internal sealed class ReferenceDataLoader(RecapDbContext database, ImageRefFactory images, GameIconIndex gameIcons)
{
    public async Task<ReferenceData> LoadAsync(long dataVersion, CancellationToken cancellationToken)
    {
        var patches = await LoadPatchesAsync(cancellationToken).ConfigureAwait(false);
        var elements = await LoadElementsAsync(cancellationToken).ConfigureAwait(false);
        var patchesById = patches.ToDictionary(patch => patch.Id);
        var elementsById = elements.ToDictionary(element => element.Id);

        var children = elements.Where(element => element.OwnerId is not null).ToLookup(element => element.OwnerId!.Value);
        ElementEntry? OwnerOf(ElementEntry element) => element.OwnerId is { } ownerId ? elementsById.GetValueOrDefault(ownerId) : null;
        foreach (var element in elements)
        {
            element.Ref = ToRef(element, OwnerOf(element), images.CreateIcon(ElementIconRule.Of(element, OwnerOf, owner => children[owner.Id], gameIcons)));
        }

        await ApplyPathLinksAsync(patchesById, elementsById, cancellationToken).ConfigureAwait(false);
        var counts = (await LoadBlockCountsAsync(cancellationToken).ConfigureAwait(false)).ToLookup(count => count.PatchId);
        var context = new SummaryContext(
            counts,
            elements.Where(element => element.LiveAppearance is not null).ToLookup(element => element.LiveAppearance!.Id),
            elements.Where(element => element.PtbAppearance is not null).ToLookup(element => element.PtbAppearance!.Id),
            patches.ToLookup(patch => patch.Version, StringComparer.Ordinal),
            elements
                .Where(element => element.Kind == ElementKind.Chapter && element.ChapterNumber is not null)
                .DistinctBy(element => element.ChapterNumber)
                .ToDictionary(element => element.ChapterNumber!, StringComparer.Ordinal));
        foreach (var patch in patches)
        {
            patch.Summary = Summarize(patch, context);
        }

        return new ReferenceData(dataVersion, patches, elements);
    }

    private async Task<List<PatchEntry>> LoadPatchesAsync(CancellationToken cancellationToken)
    {
        var patches = await database.Patches
            .AsNoTracking()
            .Select(patch => new PatchEntry
            {
                Id = patch.Id,
                Slug = patch.Slug,
                Version = patch.Version,
                VersionSort = patch.VersionSort,
                Channel = patch.Channel,
                Type = patch.Type,
                Name = patch.Name,
                ChapterNumber = patch.ChapterNumber,
                ReleasedOn = patch.ReleasedOn,
                Complete = patch.Complete,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var ordered = patches
            .OrderBy(patch => patch.ReleasedOn)
            .ThenBy(patch => patch.VersionSort)
            .ThenBy(patch => patch.Channel == Channel.Live)
            .ThenBy(patch => patch.Id)
            .ToList();
        for (var index = 0; index < ordered.Count; index++)
        {
            ordered[index].Order = index;
        }

        return ordered;
    }

    private async Task<List<ElementEntry>> LoadElementsAsync(CancellationToken cancellationToken) =>
        await database.Elements
            .AsNoTracking()
            .Select(element => new ElementEntry
            {
                Id = element.Id,
                Key = element.Key,
                Kind = element.Kind,
                Slug = element.Slug,
                Name = element.Name,
                OwnerId = element.OwnerId,
                ChapterNumber = element.ChapterNumber,
                Media = element.Media,
                NameFr = element.NameFr,
                Role = element.Role,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    private static ElementRefDto ToRef(ElementEntry element, ElementEntry? owner, ImageRefDto? icon) =>
        new(
            element.Key,
            element.Kind,
            element.Slug,
            element.Name,
            element.NameFr,
            element.Role ?? owner?.Role,
            owner is null ? null : new OwnerRefDto(owner.Key, owner.Kind, owner.Slug, owner.Name),
            icon);

    private async Task ApplyPathLinksAsync(Dictionary<long, PatchEntry> patches, Dictionary<long, ElementEntry> elements, CancellationToken cancellationToken)
    {
        var links = await (
                from link in database.BlockElements.AsNoTracking()
                join block in database.Eligible() on link.BlockId equals block.Id
                where link.Link == ElementLinkKind.Path && !BlockQueries.HistoryExcludedRoles.Contains(block.Role)
                select new PathLinkRow(link.ElementId, link.BlockId, block.PatchId, block.Role, block.Natures, block.NatureRules))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var group in links.GroupBy(link => link.ElementId))
        {
            if (!elements.TryGetValue(group.Key, out var element))
            {
                continue;
            }

            var byPatch = group.Where(link => patches.ContainsKey(link.PatchId)).ToList();
            element.ChangeCount = byPatch.Where(link => link.Role == BlockRole.Change).Select(link => link.BlockId).Distinct().Count();
            var firstLive = FirstOf(byPatch, patches, Channel.Live);
            var firstPtb = FirstOf(byPatch, patches, Channel.Ptb);
            element.FirstSeen = firstLive ?? firstPtb;
            element.LiveAppearance = AddedIn(firstLive, byPatch);
            element.PtbAppearance = AddedIn(firstPtb, byPatch);
        }
    }

    private static PatchEntry? FirstOf(List<PathLinkRow> links, Dictionary<long, PatchEntry> patches, Channel channel) =>
        links.Select(link => patches[link.PatchId]).Where(patch => patch.Channel == channel).MinBy(patch => patch.Order);

    private static PatchEntry? AddedIn(PatchEntry? first, List<PathLinkRow> links) =>
        first is not null && links.Any(link => link.PatchId == first.Id && IntroductionRule.Introduces(link.Role, link.Natures, link.NatureRules))
            ? first
            : null;

    private async Task<List<BlockCountRow>> LoadBlockCountsAsync(CancellationToken cancellationToken) =>
        await database.Eligible()
            .AsNoTracking()
            .Where(block => block.Role == BlockRole.Change || block.Role == BlockRole.Bugfix)
            .GroupBy(block => new { block.PatchId, block.Role, block.Category })
            .Select(group => new BlockCountRow(group.Key.PatchId, group.Key.Role, group.Key.Category, group.Count()))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    private PatchSummaryDto Summarize(PatchEntry patch, SummaryContext context)
    {
        var own = context.Counts[patch.Id].ToList();
        var changes = own.Where(count => count.Role == BlockRole.Change).ToList();
        var related = context.ByVersion[patch.Version].FirstOrDefault(other => other.Channel != patch.Channel);
        var appeared = patch.Channel == Channel.Live ? context.LiveAppearances[patch.Id] : context.PtbAppearances[patch.Id];
        var keyart = patch.Type == PatchType.Chapter && patch.ChapterNumber is { } number
            ? context.ChaptersByNumber.GetValueOrDefault(number)?.Media.Keyart
            : null;

        return new PatchSummaryDto(
            patch.Slug,
            patch.Version,
            patch.Channel,
            patch.Type,
            patch.Name,
            patch.ReleasedOn,
            patch.Complete,
            changes.Sum(count => count.Count),
            own.Where(count => count.Role == BlockRole.Bugfix).Sum(count => count.Count),
            [.. changes
                .GroupBy(count => count.Category)
                .Select(group => new CategoryCountDto(group.Key, group.Sum(count => count.Count)))
                .OrderByDescending(count => count.Count)
                .ThenBy(count => count.Key)],
            [.. appeared
                .GroupBy(element => element.Kind)
                .Select(group => new KindCountDto(group.Key, group.Count()))
                .OrderByDescending(count => count.Count)
                .ThenBy(count => count.Kind)],
            patch.ChapterNumber,
            images.Create(keyart),
            patch.Channel == Channel.Live ? related?.Slug : null,
            patch.Channel == Channel.Ptb ? related?.Slug : null);
    }

    private sealed record SummaryContext(
        ILookup<long, BlockCountRow> Counts,
        ILookup<long, ElementEntry> LiveAppearances,
        ILookup<long, ElementEntry> PtbAppearances,
        ILookup<string, PatchEntry> ByVersion,
        Dictionary<string, ElementEntry> ChaptersByNumber);

    private sealed record PathLinkRow(long ElementId, long BlockId, long PatchId, BlockRole Role, List<Nature> Natures, List<string> NatureRules);

    private sealed record BlockCountRow(long PatchId, BlockRole Role, Category Category, int Count);
}
