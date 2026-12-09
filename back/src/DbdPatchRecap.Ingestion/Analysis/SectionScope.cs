using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <summary>
/// Ce qu'un titre transmet à son contenu : rôle (porté par n'importe quel ancêtre, avec priorité), catégorie (titre
/// topique le plus profond), chemin d'éléments, type d'élément attendu pour une découverte (parseur-steam.md §5.1, §6.2).
/// </summary>
/// <param name="SurvivorItems">
/// Sous un titre d'objets de survivant (« Toolbox Add-On Updates ») : un killer du chemin, laissé là par une hiérarchie de
/// titres mal fermée (7.1.0, sous « Updated Killer: The Onryo »), n'est pas le propriétaire de ce qu'il contient.
/// </param>
internal sealed record SectionScope(
    int? Ordinal,
    IReadOnlyList<string> Path,
    BlockRole? Role,
    Category? Topical,
    IReadOnlyList<string> MatchedLabels,
    IReadOnlyList<ElementLink> ElementPath,
    ElementKind? DiscoveryKind,
    Role? DiscoveryRole,
    bool KillerScope,
    bool SurvivorItems = false)
{
    private static readonly BlockRole[] RolePriority =
        [BlockRole.KnownIssue, BlockRole.PtbDelta, BlockRole.PtbFix, BlockRole.Bugfix, BlockRole.Meta, BlockRole.Change];

    public static readonly SectionScope Root = new(null, [], null, null, [], [], null, null, false);

    public bool IsRoot => Ordinal is null;

    public static BlockRole? Strongest(BlockRole? current, BlockRole? candidate) =>
        (current, candidate) switch
        {
            (null, _) => candidate,
            (_, null) => current,
            ({ } left, { } right) => Array.IndexOf(RolePriority, left) <= Array.IndexOf(RolePriority, right) ? left : right,
        };

    /// <summary>Catégorie d'un contenu de ce titre ; le thème n'a de sens que pour des correctifs.</summary>
    public (Category Category, Category? Topic) Classify(BlockRole role) =>
        (Topical ?? Category.Other, role is BlockRole.Bugfix or BlockRole.PtbFix ? Topical : null);

    /// <summary>Dernier killer du chemin : propriétaire d'un add-on, d'un objet ou d'un pouvoir.</summary>
    public string? OwnerKiller(ElementCatalog catalog) =>
        SurvivorItems ? null : ElementPath.Select(link => catalog.Find(link.ElementKey)).LastOrDefault(entry => entry?.Kind == ElementKind.Killer)?.Key;
}
