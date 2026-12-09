using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Domain.Entities;

/// <summary>Titre d'une note (réel ou pseudo-titre), dans l'ordre de la note.</summary>
public class Section
{
    public long Id { get; set; }

    public long PatchId { get; set; }

    public Patch? Patch { get; set; }

    public long SourceNoteId { get; set; }

    public SourceNote? SourceNote { get; set; }

    public long? ParentId { get; set; }

    public Section? Parent { get; set; }

    public int Ordinal { get; set; }

    /// <summary>Libellé d'origine, en anglais.</summary>
    public required string Label { get; set; }

    /// <summary>Libellés d'origine des titres englobants puis de celui-ci.</summary>
    public List<string> Path { get; set; } = [];

    public BlockRole Role { get; set; }

    public Category Category { get; set; }

    public Category? Topic { get; set; }
}
