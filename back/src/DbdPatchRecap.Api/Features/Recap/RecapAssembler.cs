using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Features.Recap;

/// <summary>Bloc d'un patch de l'intervalle, dans l'ordre de publication.</summary>
internal sealed record RecapBlock(ChangeBlockDto Block, PatchRefDto Patch);

/// <summary>
/// Correctif d'un patch de l'intervalle, sans ses lignes (elles se chargent à la demande) : son thème et
/// les éléments de son chemin puis de ses mentions, dans l'ordre du bloc servi.
/// </summary>
internal sealed record RecapBugfix(PatchRefDto Patch, Category Topic, IReadOnlyList<ElementRefDto> Cited)
{
    /// <summary>Clés du bloc (<see cref="BugfixTally.ElementKeys"/>), telles que le front les recalcule sur le bloc servi.</summary>
    public IReadOnlyList<string> ElementKeys => field ??= BugfixTally.ElementKeys(Cited);

    public static RecapBugfix Of(ChangeBlockDto block, PatchRefDto patch) =>
        new(patch, BugfixTally.TopicOf(block.Topic, block.Category), [.. block.ElementPath, .. block.Mentions]);
}

internal sealed record RecapContent(
    IReadOnlyList<ElementRefDto> NewElements,
    IReadOnlyList<RecapFacetDto> Facets,
    IReadOnlyList<RecapItemDto> Items,
    IReadOnlyList<BugfixSummaryDto> Bugfixes,
    int Changes)
{
    public int Elements => Items.Count(item => item.Element is not null);

    /// <summary>
    /// Perks touchés : facettes perk dont le compte de changements est non nul, le nombre que la galerie de
    /// filtres affiche pour la rangée des compétences. Une perk seulement citée par un changement sans élément
    /// (« e.g. Corrupt Intervention ») y compte, comme le filtre la retient.
    /// </summary>
    public int Perks => Facets.Count(facet => facet.Element.Kind == ElementKind.Perk && facet.Changes > 0);

    public int BugfixCount => Bugfixes.Sum(summary => summary.Count);
}

/// <summary>
/// Regroupement du récap (règle F2), sans accès aux données. Les blocs <c>change</c> donnent un item
/// par élément le plus précis de leur chemin (ou par bloc sans élément) et une étape par patch ; les
/// correctifs ne sont que résumés par patch (compte, thèmes, clés et thème de chaque bloc) ; les facettes
/// réunissent les deux. Les autres rôles sont ignorés.
/// </summary>
internal static class RecapAssembler
{
    private const string BlockKeyPrefix = "block:";

    /// <param name="blocks">Blocs dans l'ordre de publication (patch, note, rang) ; seuls les blocs <c>change</c> comptent.</param>
    /// <param name="bugfixes">Correctifs dans l'ordre des patchs.</param>
    /// <param name="newElements">Éléments apparus dans l'intervalle (règle Nouveauté), dans l'ordre d'apparition.</param>
    /// <param name="resolve">Référence complète d'un élément par sa clé (propriétaires des facettes).</param>
    public static RecapContent Assemble(
        IReadOnlyList<RecapBlock> blocks,
        IReadOnlyList<RecapBugfix> bugfixes,
        IReadOnlyList<ElementRefDto> newElements,
        Func<string, ElementRefDto?> resolve)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        ArgumentNullException.ThrowIfNull(bugfixes);
        ArgumentNullException.ThrowIfNull(newElements);
        ArgumentNullException.ThrowIfNull(resolve);

        var newKeys = newElements.Select(element => element.Key).ToHashSet(StringComparer.Ordinal);
        var changes = blocks.Where(entry => entry.Block.Role == BlockRole.Change).ToList();
        var items = changes
            .GroupBy(KeyOf, StringComparer.Ordinal)
            .Select(group => ToItem(group.Key, [.. group], newKeys))
            .OrderBy(item => item.Category)
            .ThenBy(SortName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(SortName, StringComparer.Ordinal)
            .ThenBy(item => item.Key, StringComparer.Ordinal)
            .ToList();
        var facets = RecapFacets.Build(changes.Select(entry => FilterKeysOf(entry.Block)), bugfixes.Select(bugfix => bugfix.ElementKeys), resolve);
        return new RecapContent(newElements, facets, items, SummarizeBugfixes(bugfixes), changes.Count);
    }

    /// <summary>Une étape par patch, dans l'ordre reçu ; natures en union, ordre d'apparition.</summary>
    public static IReadOnlyList<RecapStepDto> StepsOf(IEnumerable<RecapBlock> blocks) =>
        [.. blocks
            .GroupBy(entry => entry.Patch.Id, StringComparer.Ordinal)
            .Select(group => new RecapStepDto(
                group.First().Patch,
                [.. group.SelectMany(entry => entry.Block.Natures).Distinct()],
                [.. group.Select(entry => entry.Block)]))];

    /// <summary>Élément le plus précis du chemin d'un bloc (règle F2).</summary>
    public static ElementRefDto? TargetOf(ChangeBlockDto block) => block.ElementPath.Count == 0 ? null : block.ElementPath[^1];

    /// <summary>
    /// Clés qu'un filtre d'élément du front teste sur un bloc <c>change</c> (règle Facettes) : sa cible et son
    /// propriétaire ; sans élément, ses mentions et leurs propriétaires.
    /// </summary>
    public static IReadOnlyList<string> FilterKeysOf(ChangeBlockDto block) =>
        TargetOf(block) is { } target ? BugfixTally.ElementKeys([target]) : BugfixTally.ElementKeys(block.Mentions);

    /// <returns>
    /// Un résumé par patch qui a des correctifs, dans l'ordre reçu ; <c>keys</c> et <c>categories</c> suivent
    /// l'ordre des blocs, pour que le front juge un bloc replié comme un bloc chargé.
    /// </returns>
    private static List<BugfixSummaryDto> SummarizeBugfixes(IReadOnlyList<RecapBugfix> bugfixes) =>
        [.. bugfixes
            .GroupBy(bugfix => bugfix.Patch.Id, StringComparer.Ordinal)
            .Select(group => new BugfixSummaryDto(
                group.First().Patch,
                group.Count(),
                BugfixTally.Topics(group.Select(bugfix => (bugfix.Topic, 1))),
                [.. group.Select(bugfix => bugfix.ElementKeys)],
                [.. group.Select(bugfix => bugfix.Topic)]))];

    private static string KeyOf(RecapBlock entry) => TargetOf(entry.Block)?.Key ?? BlockKeyPrefix + entry.Block.Id;

    private static RecapItemDto ToItem(string key, List<RecapBlock> blocks, HashSet<string> newKeys)
    {
        var element = TargetOf(blocks[0].Block);
        var steps = StepsOf(blocks);
        // Sans élément, l'item est un seul bloc : sa catégorie d'ingestion dit s'il est nouveau.
        var isNew = element is null ? blocks[0].Block.Category == Category.NewContent : newKeys.Contains(element.Key);
        var category = isNew ? Category.NewContent : KindCategory(element) ?? MostFrequentCategory(blocks);
        var role = element?.Role ?? blocks.Select(entry => SectionRoleRule.Infer(entry.Block.Source.SectionPath)).FirstOrDefault(found => found is not null);
        return new RecapItemDto(key, element, category, CategoriesOf(category, blocks), role, [.. steps.SelectMany(step => step.Natures).Distinct()], isNew, steps);
    }

    /// <summary>
    /// Catégorie d'affichage d'après le type d'élément (docs/api.md, « Catégorie d'un item ») ; un objet
    /// qui appartient à un tueur (jouets de The Terrifier, Hand of Vecna) est rangé avec les tueurs.
    /// </summary>
    private static Category? KindCategory(ElementRefDto? element) =>
        element?.Kind switch
        {
            ElementKind.Item when element.Owner?.Kind == ElementKind.Killer => Category.Killers,
            ElementKind.Killer or ElementKind.Power => Category.Killers,
            ElementKind.Survivor => Category.Survivors,
            ElementKind.Perk => Category.Perks,
            ElementKind.Addon => Category.Addons,
            ElementKind.Item => Category.Items,
            ElementKind.Offering => Category.Offerings,
            ElementKind.Map or ElementKind.Realm => Category.Maps,
            _ => null,
        };

    /// <summary>
    /// Catégorie la plus fréquente des blocs, la plus récente à égalité. <c>new-content</c> n'y concourt
    /// pas : il n'appartient qu'aux items nouveaux.
    /// </summary>
    private static Category MostFrequentCategory(List<RecapBlock> blocks) =>
        blocks
            .Select((entry, index) => (entry.Block.Category, Index: index))
            .Where(entry => entry.Category != Category.NewContent)
            .GroupBy(entry => entry.Category)
            .OrderByDescending(group => group.Count())
            .ThenByDescending(group => group.Max(entry => entry.Index))
            .Select(group => (Category?)group.Key)
            .FirstOrDefault() ?? Category.Other;

    /// <summary>
    /// Catégories que testent les filtres : celle de l'item et celles de ses blocs, dans l'ordre fixe.
    /// <c>new-content</c> n'y figure que pour un item nouveau, qui s'y trouve alors toujours.
    /// </summary>
    private static IReadOnlyList<Category> CategoriesOf(Category category, List<RecapBlock> blocks) =>
        [.. blocks
            .Select(entry => entry.Block.Category)
            .Where(blockCategory => blockCategory != Category.NewContent)
            .Append(category)
            .Distinct()
            .Order()];

    private static string SortName(RecapItemDto item) =>
        item.Element?.Name ?? (item.Steps[0].Blocks[0].Lines is [var first, ..] ? first.Text : string.Empty);
}
