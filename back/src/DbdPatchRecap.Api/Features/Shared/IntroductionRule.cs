using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>
/// Règle Nouveauté (docs/api.md), commune au récap, à l'état net et à <c>PatchSummary.newContent</c> :
/// un élément est introduit par <see cref="ElementEntry.LiveAppearance"/>, le premier patch live qui le
/// rattache structurellement s'il l'y porte, à n'importe quelle place du chemin, dans un bloc d'apparition
/// (<see cref="Introduces(BlockRole, IReadOnlyCollection{Nature}, IReadOnlyCollection{string})"/>), calculé
/// une fois par <see cref="ReferenceDataLoader"/>. Toute place compte : les blocs d'un nouveau tueur
/// finissent souvent sur son pouvoir, ceux d'un nouveau survivant sur ses perks.
/// </summary>
internal static class IntroductionRule
{
    /// <summary>
    /// Règle de nature que l'ingestion pose sur l'ajout placé sous un titre « New … » (parseur-steam.md §7.2,
    /// <c>NatureRules.SectionNew</c> de l'ingestion, interne à son assemblage) ; valeur stockée dans
    /// <c>change_blocks.nature_rules</c>.
    /// </summary>
    public const string SectionNewRule = "section_new";

    /// <summary>
    /// Bloc d'apparition : <c>change</c>, de nature <c>addition</c> posée par la règle <see cref="SectionNewRule"/>.
    /// Un ajout décidé sur le verbe de la ligne (« Added new chase music to The Ghost Face », « Added blood to
    /// Prestige hair ») n'en est pas un : il touche un élément qui existait déjà.
    /// </summary>
    public static bool Introduces(BlockRole role, IReadOnlyCollection<Nature> natures, IReadOnlyCollection<string> natureRules) =>
        role == BlockRole.Change && natures.Contains(Nature.Addition) && natureRules.Contains(SectionNewRule);

    /// <param name="blocks">Blocs dans l'ordre de publication ; seuls les blocs d'apparition live comptent.</param>
    /// <returns>Éléments introduits, dans l'ordre d'apparition : bloc, puis place dans le chemin (propriétaire d'abord).</returns>
    public static IReadOnlyList<ElementEntry> Introduced(IEnumerable<LoadedBlock> blocks, ReferenceData reference)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        ArgumentNullException.ThrowIfNull(reference);

        var introduced = new List<ElementEntry>();
        var seen = new HashSet<long>();
        foreach (var block in blocks.Where(IsLiveIntroduction))
        {
            foreach (var elementId in block.PathElementIds)
            {
                if (reference.ElementsById.TryGetValue(elementId, out var element)
                    && ReferenceEquals(element.LiveAppearance, block.Patch)
                    && seen.Add(elementId))
                {
                    introduced.Add(element);
                }
            }
        }

        return introduced;
    }

    private static bool IsLiveIntroduction(LoadedBlock block) =>
        block.Patch.Channel == Channel.Live && Introduces(block.Dto.Role, block.Dto.Natures, block.NatureRules);
}
