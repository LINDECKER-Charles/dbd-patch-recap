using DbdPatchRecap.Api.Features.Shared;

namespace DbdPatchRecap.Api.Features.Search;

internal enum SearchMatch
{
    Name,
    Alias,

    /// <summary>Trouvé par son nom français officiel, rendu dans <c>matchedAlias</c>.</summary>
    FrenchName,
    Owner,
}

internal sealed record ElementHitDto(ElementRefDto Element, SearchMatch Match, string? MatchedAlias, int ChangeCount);

internal sealed record ChangeHitDto(ChangeBlockDto Block, ElementRefDto? Element, string Snippet, IReadOnlyList<int[]> Highlights);

internal sealed record SearchResultDto(string Query, IReadOnlyList<ElementHitDto> Elements, IReadOnlyList<ChangeHitDto> Changes, IReadOnlyList<PatchRefDto> Patches);
