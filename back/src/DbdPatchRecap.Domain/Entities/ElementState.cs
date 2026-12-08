namespace DbdPatchRecap.Domain.Entities;

/// <summary>Texte complet d'un élément à une version (ADR 0006) : seule base de l'état net.</summary>
public class ElementState
{
    public long Id { get; set; }

    public long ElementId { get; set; }

    public Element? Element { get; set; }

    public long PatchId { get; set; }

    public Patch? Patch { get; set; }

    public long BlockId { get; set; }

    public ChangeBlock? Block { get; set; }

    public List<string> Lines { get; set; } = [];
}
