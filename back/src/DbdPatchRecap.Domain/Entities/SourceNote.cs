using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Domain.Entities;

/// <summary>Annonce archivée telle que reçue. Immuable : une modification côté source crée une nouvelle révision.</summary>
public class SourceNote
{
    public long Id { get; set; }

    public SourceKind Source { get; set; }

    /// <summary>Identifiant chez la source (gid Steam).</summary>
    public required string ExternalId { get; set; }

    public required string Title { get; set; }

    public string? Url { get; set; }

    public DateTimeOffset PublishedAt { get; set; }

    public DateTimeOffset FetchedAt { get; set; }

    public required string Content { get; set; }

    /// <summary>SHA-256 du contenu, en hexadécimal minuscule.</summary>
    public required string ContentSha256 { get; set; }

    /// <summary>
    /// Empreinte de la révision : SHA-256 du titre, d'un saut de ligne et du contenu (UTF-8, hexadécimal minuscule). Le
    /// titre décide de la classe, de la version et du type du patch : le modifier crée une révision, comme modifier le contenu.
    /// </summary>
    public required string RevisionSha256 { get; set; }

    public List<string> Tags { get; set; } = [];

    /// <summary>Révision plus récente de la même annonce ; <c>null</c> pour la révision courante.</summary>
    public long? SupersededById { get; set; }

    public SourceNote? SupersededBy { get; set; }

    public List<SourceNoteAlias> Aliases { get; set; } = [];

    public List<PatchNote> Patches { get; set; } = [];
}
