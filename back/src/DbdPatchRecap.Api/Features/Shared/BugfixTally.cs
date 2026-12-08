using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>
/// Comptes des correctifs, communs au résumé du récap (<c>BugfixSummary</c>), à ses facettes et au groupe
/// chargé à la demande (<c>BugfixGroup</c>) : tous doivent donner les mêmes comptes que les blocs servis.
/// </summary>
internal static class BugfixTally
{
    /// <summary>Thème d'un correctif : celui de sa section (Bug Fixes &gt; Perks), à défaut sa catégorie.</summary>
    public static Category TopicOf(Category? topic, Category category) => topic ?? category;

    /// <returns>Un compte par thème, nombre décroissant puis ordre des catégories.</returns>
    public static IReadOnlyList<CategoryCountDto> Topics(IEnumerable<(Category Topic, int Count)> counts) =>
        [.. counts
            .GroupBy(count => count.Topic)
            .Select(group => new CategoryCountDto(group.Key, group.Sum(count => count.Count)))
            .OrderByDescending(count => count.Count)
            .ThenBy(count => count.Key)];

    /// <summary>
    /// Clés d'un bloc pour les filtres du front (docs/api.md, <c>BugfixSummary.keys</c> et règle Facettes) :
    /// chaque élément donné puis son propriétaire, sans doublon, dans l'ordre de première apparition. Le
    /// front refait ce calcul sur <c>elementPath</c> puis <c>mentions</c> d'un bloc servi.
    /// </summary>
    public static IReadOnlyList<string> ElementKeys(IEnumerable<ElementRefDto> elements) =>
        [.. elements
            .SelectMany(element => element.Owner is null ? [element.Key] : new[] { element.Key, element.Owner.Key })
            .Distinct(StringComparer.Ordinal)];
}
