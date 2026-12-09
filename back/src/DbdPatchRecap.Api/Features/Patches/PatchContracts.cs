using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Features.Patches;

internal sealed record PatchListDto(IReadOnlyList<PatchSummaryDto> Patches);

internal sealed record SourceNoteRefDto(
    string Id,
    NoteKind Kind,
    string Title,
    string? Url,
    SourceKind Source,
    DateTimeOffset PublishedAt,
    DateTimeOffset ArchivedAt,
    bool Online);

internal sealed record PatchSectionDto(IReadOnlyList<string> Path, BlockRole Role, Category Category, IReadOnlyList<ChangeBlockDto> Blocks);

internal sealed record PatchDetailDto(
    PatchSummaryDto Patch,
    IReadOnlyList<SourceNoteRefDto> Notes,
    PatchRefDto? Previous,
    PatchRefDto? Next,
    IReadOnlyList<PatchSectionDto> Sections);

internal sealed record BugfixGroupDto(PatchRefDto Patch, IReadOnlyList<CategoryCountDto> Topics, IReadOnlyList<ChangeBlockDto> Blocks);
