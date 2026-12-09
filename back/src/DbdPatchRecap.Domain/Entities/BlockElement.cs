using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Domain.Entities;

public class BlockElement
{
    public long BlockId { get; set; }

    public ChangeBlock? Block { get; set; }

    public long ElementId { get; set; }

    public Element? Element { get; set; }

    /// <summary>Rang dans le chemin (propriétaire d'abord) ou dans la liste des mentions.</summary>
    public int Position { get; set; }

    public ElementLinkKind Link { get; set; }

    /// <summary>Règle de rattachement qui a décidé (audit).</summary>
    public required string Rule { get; set; }
}
