using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Features.Recap;

internal sealed record RecapItemDto(
    string Key,
    ElementRefDto? Element,
    Category Category,
    IReadOnlyList<Category> Categories,
    Role? Role,
    IReadOnlyList<Nature> Natures,
    bool IsNew,
    IReadOnlyList<RecapStepDto> Steps);

/// <param name="Keys">Clés de chaque bloc, ordre de la note.</param>
/// <param name="Categories">Thème de chaque bloc (<see cref="BugfixTally.TopicOf"/>), même ordre et même longueur que <paramref name="Keys"/>.</param>
internal sealed record BugfixSummaryDto(
    PatchRefDto Patch,
    int Count,
    IReadOnlyList<CategoryCountDto> Topics,
    IReadOnlyList<IReadOnlyList<string>> Keys,
    IReadOnlyList<Category> Categories);

internal sealed record RecapFacetDto(ElementRefDto Element, int Changes, int Bugfixes);

internal sealed record RecapTotalsDto(int Patches, int Changes, int Elements, int Perks, int Bugfixes);

internal sealed record RecapCoverageDto(string FloorVersion, DateOnly? FloorDate, IReadOnlyList<string> Gaps, bool StartsBeforeFloor);

internal sealed record RecapDto(
    IntervalDto Interval,
    RecapCoverageDto Coverage,
    RecapTotalsDto Totals,
    IReadOnlyList<PatchSummaryDto> Patches,
    IReadOnlyList<ElementRefDto> NewElements,
    IReadOnlyList<RecapFacetDto> Facets,
    IReadOnlyList<RecapItemDto> Items,
    IReadOnlyList<BugfixSummaryDto> Bugfixes,
    DateTimeOffset GeneratedAt);
