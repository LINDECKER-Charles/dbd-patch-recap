using System.Text.RegularExpressions;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>
/// Rôle porté par un titre de section (« Killer Perk Updates », « New Survivor: Taurie Cain », « MAP ITEM
/// ADD-ONS »). Le titre le plus proche du bloc décide, les titres de notes étant parfois mal emboîtés ; un
/// titre qui nomme les deux camps est neutre. Les add-ons des objets de survivant (trousse de soins, boîte à
/// outils, carte, clé, fiole, lampe torche) sont du côté survivant ; « Maps » seul reste neutre.
/// </summary>
internal static partial class SectionRoleRule
{
    public static Role? Infer(IReadOnlyList<string> sectionPath)
    {
        ArgumentNullException.ThrowIfNull(sectionPath);
        for (var index = sectionPath.Count - 1; index >= 0; index--)
        {
            var killer = KillerPattern().IsMatch(sectionPath[index]);
            var survivor = SurvivorPattern().IsMatch(sectionPath[index]) || SurvivorItemAddonPattern().IsMatch(sectionPath[index]);
            if (killer || survivor)
            {
                return killer == survivor ? null : killer ? Role.Killer : Role.Survivor;
            }
        }

        return null;
    }

    [GeneratedRegex(@"\bkillers?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KillerPattern();

    [GeneratedRegex(@"\bsurvivors?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SurvivorPattern();

    [GeneratedRegex(
        @"\b(?:med-?kits?|toolbox(?:es)?|maps?|keys?|fog\s+vials?|flashlights?)(?:\s+items?)?\s+add-?ons?\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SurvivorItemAddonPattern();
}
