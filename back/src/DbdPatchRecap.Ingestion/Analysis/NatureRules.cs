using System.Text.RegularExpressions;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <summary>Nature décidée pour une ligne, avec la règle qui l'a décidée (audit et rejeu).</summary>
internal readonly record struct NatureVerdict(Nature Nature, string Rule);

/// <summary>Contexte d'une ligne utile aux règles de nature.</summary>
/// <param name="SectionLabels">Libellés reconnus des titres englobants, du plus proche au plus lointain.</param>
/// <param name="InElementBlock">La ligne décrit un élément (sous un nom de compétence, d'add-on, de killer).</param>
internal readonly record struct NatureContext(IReadOnlyList<string> SectionLabels, Category Category, bool InElementBlock);

/// <summary>
/// Règles de nature dont la précision a été mesurée (parseur-steam.md §7.2, ADR 0004). <c>buff</c> et <c>nerf</c>
/// ne sont jamais attribués : le lexique de §7.3 ne produit qu'une suggestion, conservée à part.
/// </summary>
internal static partial class NatureRules
{
    public const string SectionNew = "section_new";
    public const string SectionNewRepeat = "section_new_repeat";
    public const string SectionRework = "section_rework";
    public const string Rework = "rework";
    public const string Default = "default";

    private static readonly (string Rule, Regex Pattern, Nature Nature)[] LineRules =
    [
        ("fix_verb", FixVerb(), Nature.Fix),
        ("fix_issue", FixIssue(), Nature.Fix),
        ("no_longer_bug", NoLongerBug(), Nature.Fix),
        ("removed", Removed(), Nature.Removal),
        (Rework, ReworkPattern(), Nature.Rework),
        ("rename", Rename(), Nature.Unclassified),
        ("revert", Revert(), Nature.Unclassified),
        ("added", Added(), Nature.Addition),
    ];

    public static NatureVerdict ForChangeLine(string text, NatureContext context)
    {
        foreach (var (rule, pattern, nature) in LineRules)
        {
            if (!pattern.IsMatch(text))
            {
                continue;
            }

            return rule switch
            {
                // « Added: … » dans un bloc de compétence : un changement d'effet, pas un ajout de contenu.
                "added" when context.InElementBlock => new NatureVerdict(Nature.Unclassified, "added_in_element_block"),
                Rework when Cosmetic().IsMatch(text) => new NatureVerdict(Nature.Comfort, "rework_cosmetic"),
                _ => new NatureVerdict(nature, rule),
            };
        }

        foreach (var label in context.SectionLabels)
        {
            if (SectionReworkLabel().IsMatch(label))
            {
                return new NatureVerdict(Nature.Rework, SectionRework);
            }

            if (UpdateLabel().IsMatch(label))
            {
                break;
            }

            if (SectionNewLabel().IsMatch(label))
            {
                return new NatureVerdict(Nature.Addition, SectionNew);
            }
        }

        return context.Category == Category.Ui && QualityOfLife().IsMatch(text)
            ? new NatureVerdict(Nature.Comfort, "qol_verb_in_ui_section")
            : new NatureVerdict(Nature.Unclassified, Default);
    }

    /// <summary>Proposition buff/nerf du lexique (83 % de précision mesurée) : jamais une nature attribuée.</summary>
    public static Nature? SuggestPolarity(string text)
    {
        var up = Increase().IsMatch(text);
        var down = Decrease().IsMatch(text);
        if (up == down)
        {
            return null;
        }

        var goodUp = GoodWhenUp().IsMatch(text);
        var goodDown = GoodWhenDown().IsMatch(text);
        if (goodUp == goodDown)
        {
            return null;
        }

        return (up && goodUp) || (down && goodDown) ? Nature.Buff : Nature.Nerf;
    }

    [GeneratedRegex(@"^(tentatively |partially |potentially )?(fixed|resolved|corrected)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FixVerb();

    [GeneratedRegex(@"\b(fixed|resolved|addressed) (an|a|the|several|multiple|some|various) (issues?|bugs?|crash|exploit)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FixIssue();

    [GeneratedRegex(@"\bno longer (crash|clip|get stuck|become stuck|appear|disappear|fail|play|display)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NoLongerBug();

    [GeneratedRegex(@"^(removed|removes|retired|disabled|deleted)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Removed();

    [GeneratedRegex(@"^(reworked|redesigned|overhauled|revamped)\b|\b(full|complete) rework\b|\bhas been reworked\b|\bwas reworked\b|\(rework(ed)?\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReworkPattern();

    [GeneratedRegex(@"\s[-–]\s.*\bperk \(was [A-Z][^)]*\)\s*$|name changed to|\(renamed [^)]+\)|\brenamed (to|the)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Rename();

    [GeneratedRegex(@"^revert(ed|ing)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Revert();

    [GeneratedRegex(@"^(added|adds)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Added();

    [GeneratedRegex(@"description|visual|vfx|sfx|animation", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Cosmetic();

    [GeneratedRegex(@"\brework|\bupdated (killer|survivor|map)|\boverhaul", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SectionReworkLabel();

    [GeneratedRegex(@"updates?\b|changes\b|tweaks\b|adjustments\b|from release", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UpdateLabel();

    [GeneratedRegex(@"\bnew (killer|survivor|map|realm|chapter|original|item|perk)|\bnew (killer |survivor )?perks?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SectionNewLabel();

    [GeneratedRegex(@"^(improved|updated|polished|clarified|reworded|rewrote|tweaked|adjusted the (visual|vfx|sfx|audio|ui|hud))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex QualityOfLife();

    [GeneratedRegex(@"^(increased|raised|extended)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Increase();

    [GeneratedRegex(@"^(decreased|reduced|lowered|shortened)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Decrease();

    [GeneratedRegex(@"\b(haste|movement speed|speed bonus|range|radius|tokens?|charges?|bonus|duration of (haste|endurance|undetectable)|healing speed|repair speed)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GoodWhenUp();

    [GeneratedRegex(@"\b(cooldown|penalty|cast time|charge time|recovery|time (it takes|required|to))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GoodWhenDown();
}
