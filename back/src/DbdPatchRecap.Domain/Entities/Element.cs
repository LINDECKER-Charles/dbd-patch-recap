using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Domain.Entities;

/// <summary>Élément du référentiel : personnage, compétence, add-on, carte, chapitre…</summary>
public class Element
{
    public long Id { get; set; }

    /// <summary><c>{kind}:{slug}</c>, unique et immuable ; jamais recalculée depuis le nom.</summary>
    public required string Key { get; set; }

    public ElementKind Kind { get; set; }

    public required string Slug { get; set; }

    /// <summary>Nom anglais, casse d'origine.</summary>
    public required string Name { get; set; }

    /// <summary>Forme de comparaison de <see cref="Name"/> (<see cref="Text.NameNormalizer"/>), indexée en trigrammes.</summary>
    public required string NormalizedName { get; set; }

    public string? NameFr { get; set; }

    public Role? Role { get; set; }

    public long? OwnerId { get; set; }

    public Element? Owner { get; set; }

    public string? ChapterKey { get; set; }

    /// <summary>Numéro d'un élément de type chapitre, en texte (<c>28.5</c>).</summary>
    public string? ChapterNumber { get; set; }

    /// <summary>Date indicative du référentiel ; pas une date historique fiable d'arrivée.</summary>
    public DateOnly? ReleaseDate { get; set; }

    /// <summary>Résumé du site officiel, sans valeurs chiffrées.</summary>
    public string? SummaryEn { get; set; }

    public string? SummaryFr { get; set; }

    /// <summary><c>baseGame</c>, <c>originalDLC</c>, <c>franchiseDLC</c>, tel que le référentiel le donne.</summary>
    public string? Inclusion { get; set; }

    public ElementMedia Media { get; set; } = ElementMedia.None;

    public ElementOrigin Origin { get; set; }

    public List<ElementAlias> Aliases { get; set; } = [];

    public List<Element> Children { get; set; } = [];
}
