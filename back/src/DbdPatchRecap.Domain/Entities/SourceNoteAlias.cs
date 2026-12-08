namespace DbdPatchRecap.Domain.Entities;

/// <summary>Doublon écarté chez la source (copie <c>auto_migrated</c> de Steam), gardé pour la traçabilité.</summary>
public class SourceNoteAlias
{
    public long Id { get; set; }

    public long SourceNoteId { get; set; }

    public SourceNote? SourceNote { get; set; }

    public required string ExternalId { get; set; }
}
