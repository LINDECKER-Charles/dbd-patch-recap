using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Domain.Entities;

/// <summary>
/// Unité de changement (ADR 0003) : une entrée de liste de premier niveau et ses sous-lignes, ou un
/// paragraphe isolé. La colonne générée <c>search_vector</c> (tsvector anglais de
/// <see cref="SearchText"/>) est une propriété fantôme EF nommée <c>SearchVector</c>.
/// </summary>
public class ChangeBlock
{
    public long Id { get; set; }

    public long PatchId { get; set; }

    public Patch? Patch { get; set; }

    public long SourceNoteId { get; set; }

    public SourceNote? SourceNote { get; set; }

    public long? SectionId { get; set; }

    public Section? Section { get; set; }

    /// <summary>Rang du bloc dans la note ; l'identifiant public est <c>{gid}-{ordinal}</c>.</summary>
    public int Ordinal { get; set; }

    public BlockRole Role { get; set; }

    public Category Category { get; set; }

    public Category? Topic { get; set; }

    /// <summary>Au moins une nature ; <see cref="Nature.Unclassified"/> si inconnue.</summary>
    public List<Nature> Natures { get; set; } = [];

    /// <summary>Règles qui ont décidé des natures, pour audit et rejeu.</summary>
    public List<string> NatureRules { get; set; } = [];

    /// <summary>Proposition non validée (buff/nerf), jamais affichée.</summary>
    public Nature? NatureSuggestion { get; set; }

    /// <summary>Changement annoncé pour plus tard (« WILL BE IMPLEMENTED IN … »).</summary>
    public bool Deferred { get; set; }

    /// <summary>Le bloc redonne la description complète de son élément.</summary>
    public bool FullText { get; set; }

    public required string SearchText { get; set; }

    public List<ChangeLine> Lines { get; set; } = [];

    public List<BlockElement> Elements { get; set; } = [];
}
