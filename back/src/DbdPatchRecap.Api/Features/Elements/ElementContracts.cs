using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Features.Elements;

internal sealed record ElementListDto(IReadOnlyList<ElementRefDto> Elements);

internal sealed record ElementStateDto(PatchRefDto Patch, IReadOnlyList<string> Lines);

internal sealed record HistoryEntryDto(PatchRefDto Patch, IReadOnlyList<Nature> Natures, IReadOnlyList<ChangeBlockDto> Blocks, IReadOnlyList<ChangeBlockDto> Mentions);

internal sealed record ElementChildrenDto(ElementKind Kind, IReadOnlyList<ElementRefDto> Elements);

internal sealed record ElementAliasDto(string Name, PatchRefDto? Until);

internal sealed record OfficialSummaryDto(string? En, string? Fr);

internal sealed record ElementMediaDto(ImageRefDto? Portrait, ImageRefDto? Render, ImageRefDto? Background, IReadOnlyList<ImageRefDto> Views);

internal sealed record ElementDetailDto(
    ElementRefDto Element,
    ElementRefDto? Owner,
    IReadOnlyList<ElementChildrenDto> Children,
    IReadOnlyList<ElementAliasDto> Aliases,
    PatchRefDto? FirstSeen,
    DateOnly? ReleaseDate,
    OfficialSummaryDto OfficialSummary,
    ElementStateDto? CurrentState,
    StateGap? CurrentStateGap,
    string DocumentedSince,
    ElementMediaDto Media,
    IReadOnlyList<HistoryEntryDto> History);

internal sealed record NetSideDto(PatchRefDto Patch, IReadOnlyList<DiffSegmentDto> Segments);

internal sealed record NetStateDto(
    ElementRefDto Element,
    IntervalDto Interval,
    NetSideDto? Before,
    NetSideDto? After,
    StateGap? BeforeGap,
    StateGap? AfterGap,
    PatchRefDto? IntroducedIn,
    string DocumentedSince,
    IReadOnlyList<RecapStepDto> Steps);
