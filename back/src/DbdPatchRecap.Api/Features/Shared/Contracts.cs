using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Features.Shared;

// Types partagés du contrat (docs/api.md, « Types partagés »). Les noms de propriétés donnent les
// champs JSON (camelCase) ; une valeur inconnue est écrite null, une liste vide [].

/// <param name="Framed">Image à poser dans la forme de la famille de l'élément (règle Icône) : glyphe du jeu sans cadre,
/// ou image prêtée par le propriétaire. Toujours faux hors <c>ElementRef.icon</c>.</param>
internal sealed record ImageRefDto(string Url, int? Width, int? Height, bool Framed = false);

internal sealed record OwnerRefDto(string Key, ElementKind Kind, string Slug, string Name);

internal sealed record ElementRefDto(
    string Key,
    ElementKind Kind,
    string Slug,
    string Name,
    string? NameFr,
    Role? Role,
    OwnerRefDto? Owner,
    ImageRefDto? Icon);

internal sealed record PatchRefDto(string Id, string Version, Channel Channel, PatchType Type, string? Name, DateOnly Date);

internal sealed record SourceRefDto(
    string PatchId,
    string Version,
    string NoteId,
    IReadOnlyList<string> SectionPath,
    string? Url,
    SourceKind Source,
    DateTimeOffset PublishedAt,
    DateTimeOffset ArchivedAt,
    bool Online);

internal sealed record ChangeLineDto(string Text, int Depth, LineStatus Status, string? PreviousValue, bool DevNote, bool Heading);

internal sealed record ChangeBlockDto(
    string Id,
    BlockRole Role,
    Category Category,
    Category? Topic,
    IReadOnlyList<Nature> Natures,
    IReadOnlyList<ElementRefDto> ElementPath,
    IReadOnlyList<ElementRefDto> Mentions,
    bool Deferred,
    IReadOnlyList<ChangeLineDto> Lines,
    SourceRefDto Source);

internal sealed record CoverageDto(string FloorVersion, DateOnly? FloorDate, IReadOnlyList<string> Gaps);

internal sealed record IntervalDto(DateOnly From, DateOnly To, string? FromVersion, string? ToVersion, bool ToIsLatest);

internal sealed record CategoryCountDto(Category Key, int Count);

internal sealed record KindCountDto(ElementKind Kind, int Count);

internal sealed record PatchSummaryDto(
    string Id,
    string Version,
    Channel Channel,
    PatchType Type,
    string? Name,
    DateOnly Date,
    bool Complete,
    int ChangeCount,
    int BugfixCount,
    IReadOnlyList<CategoryCountDto> Categories,
    IReadOnlyList<KindCountDto> NewContent,
    string? ChapterNumber,
    ImageRefDto? Keyart,
    string? RelatedPtbId,
    string? RelatedLiveId);

internal sealed record RecapStepDto(PatchRefDto Patch, IReadOnlyList<Nature> Natures, IReadOnlyList<ChangeBlockDto> Blocks);
