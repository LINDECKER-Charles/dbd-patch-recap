using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Domain.Entities;

/// <summary>Note rattachée à un patch. Une note qui porte plusieurs versions ayant chacune leur patch (<c>Updates 1.2.0 &amp; 1.2.1</c>) a un lien par patch.</summary>
public class PatchNote
{
    public long PatchId { get; set; }

    public Patch? Patch { get; set; }

    public long SourceNoteId { get; set; }

    public SourceNote? SourceNote { get; set; }

    public NoteKind Kind { get; set; }
}
