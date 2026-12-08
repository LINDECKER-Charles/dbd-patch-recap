using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Domain.Entities;

public class ChangeLine
{
    public long Id { get; set; }

    public long BlockId { get; set; }

    public ChangeBlock? Block { get; set; }

    public int Ordinal { get; set; }

    /// <summary>0 pour la ligne de tête du bloc.</summary>
    public int Depth { get; set; }

    /// <summary>Texte d'origine, espaces normalisés, jamais réécrit.</summary>
    public required string Text { get; set; }

    public LineStatus Status { get; set; }

    /// <summary>Contenu de « (was …) » : annotation, jamais l'état antérieur qui fait foi.</summary>
    public string? PreviousValue { get; set; }

    public bool DevNote { get; set; }

    public bool Heading { get; set; }
}
