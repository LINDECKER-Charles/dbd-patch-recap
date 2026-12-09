using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Ingestion.Model;

/// <summary>Unité de changement (ADR 0003), contrat <c>change_line</c> de parseur-steam.md §9.1 regroupé par bloc.</summary>
/// <param name="Ordinal">Rang du bloc dans la note ; l'identifiant public est <c>{gid}-{ordinal}</c>.</param>
/// <param name="SectionOrdinal">Titre le plus proche, <c>null</c> pour une note sans titre.</param>
/// <param name="Natures">Au moins une ; <see cref="Nature.Unclassified"/> si inconnue. Jamais buff/nerf déduits.</param>
/// <param name="NatureRules">Règles qui ont décidé, pour audit et rejeu.</param>
/// <param name="NatureSuggestion">Proposition buff/nerf du lexique, conservée sans être affichée.</param>
/// <param name="FullText">Le bloc redonne la description complète de son élément.</param>
/// <param name="ElementPath">Propriétaire puis sous-élément ; vide si aucun.</param>
/// <param name="Mentions">Éléments cités sans rattachement structurel.</param>
public sealed record ParsedBlock(
    int Ordinal,
    int? SectionOrdinal,
    BlockRole Role,
    Category Category,
    Category? Topic,
    IReadOnlyList<Nature> Natures,
    IReadOnlyList<string> NatureRules,
    Nature? NatureSuggestion,
    bool Deferred,
    bool FullText,
    IReadOnlyList<ParsedLine> Lines,
    IReadOnlyList<ElementLink> ElementPath,
    IReadOnlyList<ElementLink> Mentions);
