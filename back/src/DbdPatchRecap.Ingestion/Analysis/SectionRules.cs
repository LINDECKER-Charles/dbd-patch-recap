using System.Text.RegularExpressions;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <param name="Role">Rôle porté par le libellé (hérité par tout descendant, avec priorité).</param>
/// <param name="Category">Catégorie de l'application, <c>null</c> pour un libellé de rôle seul (Known Issues, PTB, planning).</param>
/// <param name="Generic">Libellé fourre-tout (Content, Misc, Features…) : catégorie <see cref="Category.Other"/>, jamais topique.</param>
internal sealed record SectionMatch(BlockRole Role, Category? Category, bool Generic)
{
    /// <summary>Le libellé fixe un thème : il l'emporte sur les libellés englobants.</summary>
    public bool Topical => Category is not null && !Generic && Role is not BlockRole.Bugfix;
}

/// <summary>Correspondance libellé de titre → rôle et catégorie (parseur-steam.md §5.2), première règle qui s'applique.</summary>
internal static partial class SectionRules
{
    private static readonly (Regex Pattern, BlockRole Role, Category? Category)[] Rules =
    [
        (KnownIssue(), BlockRole.KnownIssue, null),
        (PtbDelta(), BlockRole.PtbDelta, null),
        (PtbFix(), BlockRole.PtbFix, null),
        (Bugfix(), BlockRole.Bugfix, Category.Other),
        (Meta(), BlockRole.Meta, null),
        (NewContent(), BlockRole.Change, Category.NewContent),
        (Addons(), BlockRole.Change, Category.Addons),
        (Perks(), BlockRole.Change, Category.Perks),
        (Offerings(), BlockRole.Change, Category.Offerings),
        (Items(), BlockRole.Change, Category.Items),
        (Maps(), BlockRole.Change, Category.Maps),
        (Archives(), BlockRole.Change, Category.Systems),
        (Killers(), BlockRole.Change, Category.Killers),
        (Survivors(), BlockRole.Change, Category.Survivors),
        (Events(), BlockRole.Change, Category.Events),
        (Interface(), BlockRole.Change, Category.Ui),
        (Systems(), BlockRole.Change, Category.Systems),
    ];

    /// <summary>Libellé normalisé : minuscules, espaces fusionnés, <c>:</c> final retiré.</summary>
    public static string NormalizeLabel(string label) =>
        TrailingColon().Replace(Spaces().Replace(label.Trim(), " "), string.Empty).ToLowerInvariant();

    public static SectionMatch? Match(string label)
    {
        var normalized = NormalizeLabel(label);
        if (normalized.Length == 0 || ElementPrefix().IsMatch(normalized))
        {
            return null;
        }

        foreach (var (pattern, role, category) in Rules)
        {
            if (pattern.IsMatch(normalized))
            {
                var generic = role == BlockRole.Change && (GenericLabel().IsMatch(normalized) || DlcLabel().IsMatch(normalized));
                return new SectionMatch(role, generic ? Category.Other : category, generic);
            }
        }

        return null;
    }

    /// <summary>Le libellé correspond à une règle de catégorie : il peut être promu en pseudo-titre (§4.2).</summary>
    public static bool IsCategoryLabel(string label) => Match(label)?.Category is not null;

    // « Hex: », « Boon: »… ouvrent un nom de compétence, jamais une section.
    [GeneratedRegex(@"^(hex|boon|scourge hook|invocation|teamwork)\s*:", RegexOptions.CultureInvariant)]
    private static partial Regex ElementPrefix();

    [GeneratedRegex(@"^(content|contents|features?|misc|miscellaneous|general|other|others|changes|updates?|content updates|important|balance|balancing|balance changes|gameplay features|features? (&|and) content|content (&|and) features?|general changes|other changes)$", RegexOptions.CultureInvariant)]
    private static partial Regex GenericLabel();

    // « Halloween DLC Changes » (9.4.0), « Hellraiser DLC Changes » (9.0.0) : ce que devient le contenu d'un DLC (perks
    // généralisés, map retirée), ni un événement ni un système.
    [GeneratedRegex(@"\bdlc\b", RegexOptions.CultureInvariant)]
    private static partial Regex DlcLabel();

    [GeneratedRegex(@"^known issues?\b", RegexOptions.CultureInvariant)]
    private static partial Regex KnownIssue();

    [GeneratedRegex(@"public test build \(ptb\) adjustments|^ptb adjustments|^changes from (the )?ptb|^ptb changes|^changes since (the )?ptb|^post-ptb", RegexOptions.CultureInvariant)]
    private static partial Regex PtbDelta();

    [GeneratedRegex(@"^ptb bug ?fix|^(bug )?fixe[sd] from (the )?ptb", RegexOptions.CultureInvariant)]
    private static partial Regex PtbFix();

    [GeneratedRegex(@"bug ?fix|^fixes$|^bugs?$", RegexOptions.CultureInvariant)]
    private static partial Regex Bugfix();

    [GeneratedRegex(@"^(release (schedule|information)|patch notes?|release notes?|schedule|planned|steam|windows store|ps4|ps5|playstation|xbox|switch|nintendo switch|stadia|all platforms|egs|epic games store|addendum|update releases)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Meta();

    [GeneratedRegex(@"^new (killer|survivor|map|chapter|realm|content|original|licensed)|^new (killer|survivor) perks?|^(killer|survivor|map)\s*:", RegexOptions.CultureInvariant)]
    private static partial Regex NewContent();

    [GeneratedRegex(@"add-?ons?\b", RegexOptions.CultureInvariant)]
    private static partial Regex Addons();

    [GeneratedRegex(@"\bperks?\b|\bhex\b|\bboon\b", RegexOptions.CultureInvariant)]
    private static partial Regex Perks();

    [GeneratedRegex(@"\bofferings?\b", RegexOptions.CultureInvariant)]
    private static partial Regex Offerings();

    [GeneratedRegex(@"\bitems?\b|flashlights?|med-?kits?|toolbox|fog vials?|\bkeys?\b", RegexOptions.CultureInvariant)]
    private static partial Regex Items();

    // « Map of the Realm » (add-on de The Knight, 8.1.0) n'est ni une map ni un royaume.
    [GeneratedRegex(@"environment|\bmaps?\b(?! of the\b)|(?<!\bof the )\brealms?\b|level design|\btiles?\b|layout", RegexOptions.CultureInvariant)]
    private static partial Regex Maps();

    [GeneratedRegex(@"^(the )?archives?\b", RegexOptions.CultureInvariant)]
    private static partial Regex Archives();

    [GeneratedRegex(@"^the [a-z' ]+$|\bkillers?\b|\bpower\b|\bthe [a-z]+\b.*(changes|update)", RegexOptions.CultureInvariant)]
    private static partial Regex Killers();

    [GeneratedRegex(@"\bsurvivors?\b", RegexOptions.CultureInvariant)]
    private static partial Regex Survivors();

    [GeneratedRegex(@"\bevents?\b|\bmodes?\b|2v8|chaos shuffle|lights out|modifier|haunted by daylight|anniversary|bone chill|blood moon|halloween|custom (games|matches)", RegexOptions.CultureInvariant)]
    private static partial Regex Events();

    [GeneratedRegex(@"\bui\b|\bux\b|\bhud\b|user interface|quality of life|\bqol\b|accessibility|audio|sound|music|localization|settings|controls?|store|lobby|menu|onboarding|tutorial|visuals?|graphics|animations?|cosmetics?|characters?$|vfx|camera|discord|friends|social|platform|performance|optimi[sz]ation|auras customization|loadouts?|spectat", RegexOptions.CultureInvariant)]
    private static partial Regex Interface();

    // Mots courts bornés en tête (pluriels et dérivés admis) : « Franklin's Demise » (rank), « Memorial Flower » (mori),
    // « High Current Upgrade » (grade) sont des noms, pas des systèmes. « misc » et « other » sont des mots entiers :
    // « Mischief List », « Mother-Daughter Ring » (add-ons) ne sont pas des libellés.
    [GeneratedRegex(@"balanc|gameplay|systems?|features?|mechanics?|progression|bloodweb|bloodpoints|matchmaking|archives?|\btome|\bquest|challenges?|\brift|emblems?|\brank|\bgrade|status effects?|basekit|anti-?camp|\bhook|generators?|totems?|exit gates?|\bhatch|endgame|\bmori|diminishing|tunables|scoring|score events?|dedicated servers|bots?\b|crossplay|cross-?progression|anti-?cheat|shrine|abandon|\bmisc(?:ellaneous)?\b|general|\bothers?\b|changes|updates?|content|important", RegexOptions.CultureInvariant)]
    private static partial Regex Systems();

    [GeneratedRegex(@"[:\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingColon();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
