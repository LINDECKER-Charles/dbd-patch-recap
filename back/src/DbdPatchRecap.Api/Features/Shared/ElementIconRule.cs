using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>Image d'un élément, relative au fonds. <paramref name="Framed"/> : à poser dans la forme de sa famille.</summary>
internal readonly record struct ElementIconPath(string Path, bool Framed);

/// <summary>
/// Règle Icône (docs/api.md) : l'image qui représente un élément dans <c>ElementRef.icon</c>, la première qui existe :
/// <list type="number">
/// <item>la sienne (icône, à défaut portrait), telle quelle : le site officiel la publie cadrée ;</item>
/// <item>perk, add-on, objet ou offrande : son icône du jeu (<see cref="GameIconIndex"/>, ADR 0013), glyphe sans
/// cadre, posé dans la forme de la famille ;</item>
/// <item>add-on ou objet d'un tueur : l'icône de son pouvoir, à défaut son portrait ; d'un autre propriétaire
/// (pouvoir, objet de survivant) : l'image propre de ce propriétaire ; image prêtée, posée dans la forme de la
/// famille pour ne pas passer pour celle du propriétaire (ADR 0011) ;</item>
/// <item>map : la première vue de son royaume ; royaume : sa première vue.</item>
/// </list>
/// Sinon <c>null</c> : le front montre le pictogramme de la famille. Un chapitre n'emprunte pas son key art, que la
/// charte réserve à la chronologie et à la fiche patch.
/// </summary>
internal static class ElementIconRule
{
    /// <param name="ownerOf">Propriétaire d'un élément, <c>null</c> s'il n'en a pas.</param>
    /// <param name="childrenOf">Éléments rattachés à un propriétaire (le pouvoir d'un tueur).</param>
    public static ElementIconPath? Of(
        ElementEntry element,
        Func<ElementEntry, ElementEntry?> ownerOf,
        Func<ElementEntry, IEnumerable<ElementEntry>> childrenOf,
        GameIconIndex gameIcons)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(ownerOf);
        ArgumentNullException.ThrowIfNull(gameIcons);
        if (Own(element) is { } own)
        {
            return new ElementIconPath(own, Framed: false);
        }

        var owner = ownerOf(element);
        if (element.Kind is ElementKind.Perk or ElementKind.Addon or ElementKind.Item or ElementKind.Offering
            && gameIcons.PathOf(element.Kind, element.Name, element.Role, owner is { Kind: ElementKind.Killer } ? owner.Key : null) is { } glyph)
        {
            return new ElementIconPath(glyph, Framed: true);
        }

        return element.Kind switch
        {
            ElementKind.Addon or ElementKind.Item when owner is not null && Borrowed(owner, childrenOf) is { } borrowed => new ElementIconPath(borrowed, Framed: true),
            ElementKind.Map when owner is { Kind: ElementKind.Realm } && FirstView(owner) is { } view => new ElementIconPath(view, Framed: false),
            ElementKind.Realm when FirstView(element) is { } view => new ElementIconPath(view, Framed: false),
            _ => null,
        };
    }

    private static string? Own(ElementEntry element) => element.Media.Icon ?? element.Media.Portrait;

    private static string? FirstView(ElementEntry element) => element.Media.Views is [var first, ..] ? first : null;

    /// <summary>Image prêtée par le propriétaire : pour un tueur, son pouvoir parle mieux d'un add-on que son visage.</summary>
    private static string? Borrowed(ElementEntry owner, Func<ElementEntry, IEnumerable<ElementEntry>> childrenOf) =>
        owner.Kind == ElementKind.Killer
            ? childrenOf(owner).FirstOrDefault(child => child.Kind == ElementKind.Power && child.Media.Icon is not null)?.Media.Icon ?? Own(owner)
            : Own(owner);
}
