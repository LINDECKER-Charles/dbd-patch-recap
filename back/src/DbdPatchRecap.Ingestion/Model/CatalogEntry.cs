using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Ingestion.Model;

/// <param name="ChapterNumber">Numéro d'un élément de type chapitre (<c>28.5</c>), sinon <c>null</c>.</param>
/// <param name="ReleaseDate">Date indicative du référentiel (sortie d'un chapitre).</param>
public sealed record CatalogEntry(
    string Key,
    ElementKind Kind,
    string Name,
    Role? Role,
    string? OwnerKey,
    ElementOrigin Origin,
    IReadOnlyList<string> Aliases,
    string? ChapterNumber = null,
    DateOnly? ReleaseDate = null);
