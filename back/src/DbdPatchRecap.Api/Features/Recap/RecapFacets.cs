using System.Collections.Frozen;
using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;

namespace DbdPatchRecap.Api.Features.Recap;

/// <summary>
/// Facettes du récap (docs/api.md, règle « Facettes ») : éléments que le front propose en filtre, avec les
/// comptes que donnerait ce filtre. Un bloc compte une fois pour chacune de ses clés : celles de
/// <see cref="RecapAssembler.FilterKeysOf"/> pour un changement, de <see cref="BugfixTally.ElementKeys"/>
/// pour un correctif (<c>BugfixSummary.keys</c>).
/// </summary>
internal static class RecapFacets
{
    private const string Article = "the ";

    /// <summary>Types filtrables, dans l'ordre d'affichage.</summary>
    private static readonly FrozenDictionary<ElementKind, int> KindRank = new[]
        {
            ElementKind.Killer, ElementKind.Survivor, ElementKind.Power, ElementKind.Perk,
            ElementKind.Addon, ElementKind.Item, ElementKind.Offering, ElementKind.Map,
        }
        .Select((kind, rank) => (kind, rank))
        .ToFrozenDictionary(pair => pair.kind, pair => pair.rank);

    /// <param name="changeKeys">Clés de chaque bloc <c>change</c> de l'intervalle (<see cref="RecapAssembler.FilterKeysOf"/>).</param>
    /// <param name="bugfixKeys">Clés de chaque bloc <c>bugfix</c> de l'intervalle (<see cref="BugfixTally.ElementKeys"/>).</param>
    /// <param name="resolve">Référence complète (icône comprise) d'une clé ; les propriétaires n'en ont qu'un résumé dans les blocs.</param>
    /// <returns>Facettes par type (ordre d'affichage) puis par nom sans « The », casse et accents ignorés.</returns>
    public static IReadOnlyList<RecapFacetDto> Build(
        IEnumerable<IReadOnlyList<string>> changeKeys,
        IEnumerable<IReadOnlyList<string>> bugfixKeys,
        Func<string, ElementRefDto?> resolve)
    {
        ArgumentNullException.ThrowIfNull(changeKeys);
        ArgumentNullException.ThrowIfNull(bugfixKeys);
        ArgumentNullException.ThrowIfNull(resolve);

        var changes = CountByKey(changeKeys);
        var bugfixes = CountByKey(bugfixKeys);
        return [.. changes.Keys
            .Union(bugfixes.Keys, StringComparer.Ordinal)
            .Select(resolve)
            .OfType<ElementRefDto>()
            .Where(element => KindRank.ContainsKey(element.Kind))
            .Select(element => new RecapFacetDto(element, changes.GetValueOrDefault(element.Key), bugfixes.GetValueOrDefault(element.Key)))
            .OrderBy(facet => KindRank[facet.Element.Kind])
            .ThenBy(facet => SortName(facet.Element.Name), StringComparer.Ordinal)
            .ThenBy(facet => facet.Element.Key, StringComparer.Ordinal)];
    }

    /// <summary>Nom de tri : forme normalisée (sans accents, minuscules), article initial « The » retiré.</summary>
    internal static string SortName(string name)
    {
        var normalized = NameNormalizer.Normalize(name);
        return normalized.StartsWith(Article, StringComparison.Ordinal) ? normalized[Article.Length..] : normalized;
    }

    private static Dictionary<string, int> CountByKey(IEnumerable<IReadOnlyList<string>> blocks)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var key in blocks.SelectMany(keys => keys))
        {
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }

        return counts;
    }
}
