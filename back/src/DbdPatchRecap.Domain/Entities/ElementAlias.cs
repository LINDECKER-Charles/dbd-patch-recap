using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Domain.Entities;

public class ElementAlias
{
    public long Id { get; set; }

    public long ElementId { get; set; }

    public Element? Element { get; set; }

    public required string Alias { get; set; }

    /// <summary>Forme de comparaison (<see cref="Text.NameNormalizer"/>), indexée en trigrammes.</summary>
    public required string Normalized { get; set; }

    /// <summary>Dernier patch où ce nom avait cours ; <c>null</c> si le nom n'est pas un ancien nom daté.</summary>
    public long? UntilPatchId { get; set; }

    public Patch? UntilPatch { get; set; }

    public AliasSource Source { get; set; }
}
