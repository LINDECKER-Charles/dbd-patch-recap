using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>
/// Règle Icône (docs/api.md) : l'image qui représente un élément dans <c>ElementRef.icon</c>. D'abord la
/// sienne (icône, à défaut portrait) ; sinon celle que le fonds tient pour lui, car il ne publie ni add-on,
/// ni objet, ni offrande, ni vue de map (ADR 0011) :
/// <list type="bullet">
/// <item>add-on ou objet d'un tueur : l'icône de son pouvoir, à défaut son portrait ; d'un autre
/// propriétaire (pouvoir, objet de survivant) : l'image propre de ce propriétaire ;</item>
/// <item>map : la première vue de son royaume ; royaume : sa première vue.</item>
/// </list>
/// Rend un chemin relatif au fonds, ou <c>null</c> : le front montre alors le pictogramme de la famille. Un
/// chapitre n'emprunte pas son key art, que la charte réserve à la chronologie et à la fiche patch.
/// </summary>
internal static class ElementIconRule
{
    /// <param name="ownerOf">Propriétaire d'un élément, <c>null</c> s'il n'en a pas.</param>
    /// <param name="childrenOf">Éléments rattachés à un propriétaire (le pouvoir d'un tueur).</param>
    public static string? PathOf(
        ElementEntry element,
        Func<ElementEntry, ElementEntry?> ownerOf,
        Func<ElementEntry, IEnumerable<ElementEntry>> childrenOf) =>
        Own(element) ?? element.Kind switch
        {
            ElementKind.Addon or ElementKind.Item => ownerOf(element) is { } owner ? Borrowed(owner, childrenOf) : null,
            ElementKind.Map => ownerOf(element) is { Kind: ElementKind.Realm } realm ? FirstView(realm) : null,
            ElementKind.Realm => FirstView(element),
            _ => null,
        };

    private static string? Own(ElementEntry element) => element.Media.Icon ?? element.Media.Portrait;

    private static string? FirstView(ElementEntry element) => element.Media.Views is [var first, ..] ? first : null;

    /// <summary>Image prêtée par le propriétaire : pour un tueur, son pouvoir parle mieux d'un add-on que son visage.</summary>
    private static string? Borrowed(ElementEntry owner, Func<ElementEntry, IEnumerable<ElementEntry>> childrenOf) =>
        owner.Kind == ElementKind.Killer
            ? childrenOf(owner).FirstOrDefault(child => child.Kind == ElementKind.Power && child.Media.Icon is not null)?.Media.Icon ?? Own(owner)
            : Own(owner);
}
