namespace DbdPatchRecap.Infrastructure.Catalog;

/// <summary>Format 1 de <c>tools/catalog/catalog.seed.json</c> (docs/ingestion/referentiel.md §3) ; champs inutiles ignorés.</summary>
internal sealed record CatalogSeedDocument(int Format, IReadOnlyList<CatalogSeedElement> Elements);

internal sealed record CatalogSeedElement(
    string Key,
    string Kind,
    string Name,
    string? NameFr,
    string? Role,
    string? OwnerKey,
    string? ChapterKey,
    string? ReleaseDate,
    string? Description,
    string? DescriptionFr,
    IReadOnlyList<string>? Aliases,
    string? Inclusion,
    string? Number,
    CatalogSeedMedia? Media);

internal sealed record CatalogSeedMedia(
    string? Icon,
    string? Portrait,
    string? Render,
    string? RenderAlt,
    string? Background,
    string? BackgroundAlt,
    string? Keyart,
    string? Logo,
    IReadOnlyList<string>? Views);
