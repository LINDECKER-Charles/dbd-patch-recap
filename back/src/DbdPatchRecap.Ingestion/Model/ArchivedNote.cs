using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Ingestion.Model;

/// <summary>Révision archivée d'une annonce : l'entrée du parseur, rejouable sans retélécharger.</summary>
public sealed record ArchivedNote(
    long Id,
    SourceKind Source,
    string ExternalId,
    string Title,
    string? Url,
    DateTimeOffset PublishedAt,
    DateTimeOffset FetchedAt,
    string Content,
    string ContentSha256,
    IReadOnlyList<string> Tags);
