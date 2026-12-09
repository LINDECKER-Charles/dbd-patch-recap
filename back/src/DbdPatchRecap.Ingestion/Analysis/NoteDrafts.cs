using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <summary>Ligne d'un bloc avant finalisation.</summary>
internal sealed record LineDraft(string Text, int Depth, bool Heading, bool DevNote, bool Delta, string? PreviousValue)
{
    /// <summary>Ligne de description : ni titre de groupe, ni note de développeur.</summary>
    public bool Describes => !Heading && !DevNote;
}

/// <summary>Bloc (ADR 0003) avant les règles qui dépendent des autres notes (ajout au premier patch live).</summary>
internal sealed class BlockDraft
{
    public required int Ordinal { get; init; }

    public required int? SectionOrdinal { get; init; }

    public required BlockRole Role { get; set; }

    public required Category Category { get; init; }

    public required Category? Topic { get; init; }

    public required List<LineDraft> Lines { get; init; }

    /// <summary>Élément nommé par la tête du bloc, résolu dans le référentiel.</summary>
    public required CatalogEntry? Own { get; init; }

    public required IReadOnlyList<ElementLink> Path { get; init; }

    public required IReadOnlyList<ElementLink> Mentions { get; init; }

    /// <summary>Anciens noms annoncés par les lignes du bloc (« Second Wind - Steve Harrington Perk (was Renewal) »).</summary>
    public required IReadOnlyList<ElementAliasSignal> Renames { get; init; }

    /// <summary>Renommages dont le nouveau nom n'est pas encore connu (« X is now Y » avant la découverte de Y).</summary>
    public IReadOnlyList<RenameSignal> PendingRenames { get; init; } = [];

    public List<Nature> Natures { get; set; } = [];

    public List<string> NatureRules { get; set; } = [];

    public Nature? NatureSuggestion { get; set; }

    public bool Deferred { get; set; }

    /// <summary>Texte complet de l'élément porté par le bloc (ADR 0006), vide sinon.</summary>
    public IReadOnlyList<string> State { get; set; } = [];

    public bool FullText => State.Count > 0;

    public bool HasRule(string rule) => NatureRules.Contains(rule, StringComparer.Ordinal);
}

/// <summary>Analyse d'une note indépendante du reste de l'archive.</summary>
/// <param name="ChangeLineCount">Lignes de changement (rôles change et bugfix, hors titres et notes de développeur) : base de la complétude (§2.1).</param>
/// <param name="AnnouncesNewCharacter">Un titre de la note annonce un nouveau killer ou survivant (repli du type chapitre, §1.4).</param>
internal sealed record NoteAnalysis(
    IReadOnlyList<ParsedSection> Sections,
    IReadOnlyList<BlockDraft> Blocks,
    int ChangeLineCount,
    bool AnnouncesNewCharacter);
