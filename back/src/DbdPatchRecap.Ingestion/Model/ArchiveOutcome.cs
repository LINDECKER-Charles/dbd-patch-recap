namespace DbdPatchRecap.Ingestion.Model;

public enum ArchiveStatus
{
    /// <summary>Même source, même identifiant, même empreinte : rien n'est écrit.</summary>
    Unchanged,

    /// <summary>Première archive de cette annonce.</summary>
    Created,

    /// <summary>Contenu modifié à la source : nouvelle révision, la précédente pointe vers elle.</summary>
    Revised,
}

public sealed record ArchiveOutcome(long SourceNoteId, ArchiveStatus Status)
{
    public bool IsNew => Status != ArchiveStatus.Unchanged;
}
