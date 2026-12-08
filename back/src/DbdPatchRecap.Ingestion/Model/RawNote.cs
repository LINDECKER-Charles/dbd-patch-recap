using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Ingestion.Model;

/// <summary>Annonce telle que reçue de la source, avant archivage.</summary>
public sealed record RawNote(
    SourceKind Source,
    string ExternalId,
    string Title,
    string? Url,
    DateTimeOffset PublishedAt,
    string Content,
    IReadOnlyList<string> Tags);
