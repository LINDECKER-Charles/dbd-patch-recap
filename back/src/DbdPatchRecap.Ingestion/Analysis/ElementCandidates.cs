using System.Text.RegularExpressions;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Markup;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <summary>Ancien et nouveau nom d'un élément renommé (parseur-steam.md §6.1, règle <c>rename</c>).</summary>
/// <param name="Sentence">
/// Phrase « Ancien is now Nouveau » : rien ne la distingue d'une phrase ordinaire (« The Killer is now Undetectable. »),
/// le nouveau nom doit donc déjà être un élément connu ; il ne fait jamais découvrir d'élément.
/// </param>
/// <param name="Annotation">
/// Annotation <c>(was Ancien)</c> d'une tête nue (« Sharpened Mount (was Chain Mail Fragment): », 8.1.0) : elle ne vaut que
/// pour l'add-on que la tête désigne, jamais pour un nom résolu après coup.
/// </param>
internal sealed record RenameSignal(string OldName, string NewName, bool Sentence = false, bool Annotation = false);

/// <summary>Nom d'élément porté par une ligne ou un titre (parseur-steam.md §6.2), avant résolution dans le référentiel.</summary>
internal static partial class ElementCandidates
{
    private const int MaxBoldNameLength = 60;
    private const int MaxNameWords = 6;

    private static readonly HashSet<string> NotElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "note", "dev note", "feature", "content", "important", "cooldown", "steam", "egs", "ps4", "ps5", "xbox", "switch",
        "all platforms", "console", "consoles", "pc", "nintendo switch", "reminder", "update", "warning", "known issue",
        "stadia", "windows store", "planned", "power", "addons", "add-ons", "perks", "special ability", "special attack",
        "special items", "special action", "update releases", "effect", "base game", "description",

        // Raretés et libellé d'événement : un en-tête de groupe (« Common », 7.7.0), jamais un add-on.
        "common", "uncommon", "rare", "very rare", "ultra rare", "visceral", "iridescent", "event",

        // Famille de perk seule : « Invocation: Weaving Spiders » se lit en entier, pas comme un préfixe « Invocation: ».
        "hex", "boon", "scourge hook", "invocation", "teamwork",
    };

    private static readonly HashSet<string> TitleMinorWords = new(StringComparer.Ordinal) { "a", "an", "and", "by", "for", "from", "in", "of", "on", "or", "the", "to", "with" };

    /// <summary>
    /// Nom porté par la ligne : texte entièrement gras, nom à famille entre guillemets, préfixe gras suivi d'un séparateur,
    /// ou préfixe texte <c>Nom:</c> / <c>Nom - </c>.
    /// </summary>
    public static string? Of(NoteNode node)
    {
        var text = node.Text;
        if (node.AllBold && text.Length <= MaxBoldNameLength && !text.EndsWith('.'))
        {
            return Normalize(text.TrimEnd(':', ' ').Trim());
        }

        // « "Discipline" - Class III: », « "Order" - Class I add-on: » : le tiret appartient au nom de l'add-on.
        if (QuotedFamilyName().Match(text) is { Success: true } quoted)
        {
            return Normalize(quoted.Groups["name"].Value);
        }

        if (node.BoldPrefix.Length is > 0 and <= MaxBoldNameLength)
        {
            var prefix = node.BoldPrefix.TrimEnd(':', ' ').Trim();
            var rest = text.Length >= node.BoldPrefix.Length ? text[node.BoldPrefix.Length..].TrimStart() : string.Empty;
            if (prefix.Length > 0 && (rest.StartsWith(':') || rest.StartsWith('-') || rest.StartsWith('–') || node.BoldPrefix.TrimEnd().EndsWith(':')
                || (rest.Length > 0 && Decoration().Replace(" " + rest, string.Empty).Length == 0)))
            {
                return Normalize(prefix);
            }
        }

        // « Common – Trick Pouch » : la rareté n'est pas le nom, le nom est tout ce qui suit.
        if (RarityPrefix().Match(text) is { Success: true } rarity && text[rarity.Length..] is var rated
            && rated.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= MaxNameWords && !rated.TrimEnd().EndsWith('.'))
        {
            return Normalize(rated.TrimEnd(':', ' ').Trim());
        }

        if (TextPrefix().Match(text) is { Success: true } match)
        {
            var name = (match.Groups["family"].Value + match.Groups["name"].Value).Trim();
            if (name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= MaxNameWords)
            {
                return Normalize(name);
            }
        }

        return null;
    }

    /// <summary>
    /// Tête réduite à un nom, sans mise en forme ni texte après le séparateur (« [*] Cross-Examination », « Autodidact: »,
    /// « Mirror Shard (Rework): »), au-dessus de sous-lignes. Rien ne la distingue d'un libellé quelconque : elle ne nomme un
    /// élément que si le référentiel la reconnaît, ou si la section attend un type d'élément.
    /// </summary>
    /// <param name="leaf">Entrée sans sous-lignes, réduite à un nom (« Affected Perks » : « Blood Echo », 7.6.0).</param>
    public static string? Bare(NoteNode node, bool leaf = false)
    {
        if (leaf ? node.Children.Count > 0 : !node.Children.Exists(child => child.IsText))
        {
            return null;
        }

        var text = FormerValue().Replace(node.Text.Trim().TrimEnd(':', ' '), string.Empty).Trim();
        return text.Length == 0 || text[^1] is '.' or '!' or '?' || text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > MaxNameWords
            ? null
            : Normalize(text);
    }

    /// <summary>
    /// Entrée <c>Nom (Propriétaire)</c> (« Blind Warrior - White (Wraith) », « Broken Hilt (Knight) », liste Mangled de
    /// 7.6.0) : le nom de l'élément, en entier, et celui de son propriétaire, encore à résoudre.
    /// </summary>
    public static (string Name, string Owner)? OwnedName(string text) =>
        OwnerSuffix().Match(text.Trim()) is { Success: true } match && Normalize(match.Groups["name"].Value) is { } name
            ? (name, match.Groups["owner"].Value)
            : null;

    /// <summary>
    /// Marque d'add-on dans la tête (« Scarlet Egg Add-On », « Moldy Electrode add-on: », « Addon Vorpal Sword: », « "Order" -
    /// Class I add-on: », 3.5.0) : la tête désigne un add-on même hors d'un titre d'add-ons.
    /// </summary>
    public static bool MarksAddon(string text) => AddonMarker().IsMatch(text);

    /// <summary>
    /// Préfixe texte à tiret, <c>Nom - texte</c> (« Mother-Daughter Ring - the movement speed bonus… », 7.1.0), ou nom à famille
    /// entre guillemets (« "Discipline" - Class III: », 7.6.0).
    /// </summary>
    public static bool HasDashPrefix(string text) => DashPrefix().IsMatch(text);

    /// <summary>
    /// Seul add-on cité au singulier dans la phrase, nom d'au moins deux mots (« Reduced the cooldown reduction effect of the
    /// Duct Tape addon to 3s », 10.3.2 ; « The Mischief List add-on now increased… », 8.6.0). Deux add-ons différents ne
    /// désignent aucun des deux ; un seul mot (« the Windstorm addon », famille d'add-ons de The Wraith) ne suffit pas.
    /// </summary>
    public static string? AddonInSentence(string text)
    {
        var names = AddonCitation().Matches(text).Select(match => match.Groups["name"].Value).Distinct(StringComparer.Ordinal).ToList();
        return names is [var name] ? Normalize(name) : null;
    }

    /// <summary>Phrase qui désigne son add-on (« The Mural Sketch add-on now grants… », 8.6.0).</summary>
    public static string? AddonSubject(string text) =>
        AddonSentence().Match(text) is { Success: true } match ? Normalize(match.Groups["name"].Value) : null;

    /// <summary>Retire les décorations (« New Killer: », « Addon », « (Rework) », rareté en tête ou entre parenthèses, killer entre parenthèses) et rejette verbes et libellés de section.</summary>
    public static string? Normalize(string name) => Clean(name) is { } cleaned && !IsSectionLabel(cleaned) ? cleaned : null;

    /// <summary>
    /// Ancien nom d'un renommage : nettoyé comme un nom, sans le garde-fou des libellés de section (« Sole Survivor is now
    /// Down to the Last », 9.4.0) ; le nouveau nom, lui, doit désigner un élément connu.
    /// </summary>
    private static string? FormerNameOf(string name) => Clean(name);

    private static string? Clean(string name)
    {
        var cleaned = Unquote(NewPrefix().Replace(name, string.Empty));
        cleaned = FormerValue().Replace(cleaned, string.Empty);
        cleaned = Decoration().Replace(cleaned, string.Empty);
        cleaned = FormerName().Replace(cleaned, string.Empty);
        cleaned = AddonPrefix().Replace(cleaned, string.Empty);
        cleaned = RarityPrefix().Replace(cleaned, string.Empty);
        cleaned = AddonSuffix().Replace(cleaned, string.Empty).Trim();

        if (cleaned.Length < 3 || (NotAName().IsMatch(cleaned) && !TheSomething().IsMatch(cleaned)))
        {
            return null;
        }

        return NotElements.Contains(cleaned) ? null : cleaned;
    }

    /// <summary>
    /// Guillemets d'un nom : ceux qui l'entourent en entier (« "Philly" », « 'Made For This' ») sont retirés, une paire
    /// intérieure reste pour la lecture du nom (« "Bad Man's" Last Breath », famille « "Order" - Class I » que la garde de
    /// découverte reconnaît à son guillemet), un guillemet isolé est retiré. Le nom enregistré est fixé à la découverte.
    /// </summary>
    private static string Unquote(string name)
    {
        var trimmed = name.Trim().Trim('\'').Trim();
        if (trimmed.Length > 1 && trimmed[0] == '"' && trimmed[^1] == '"' && trimmed.IndexOf('"', 1) == trimmed.Length - 1)
        {
            return trimmed[1..^1].Trim();
        }

        return trimmed.Count(character => character == '"') % 2 == 0 ? trimmed : trimmed.Replace("\"", string.Empty, StringComparison.Ordinal).Trim();
    }

    /// <summary>Libellé de rôle (« Known Issues ») ou de section court (« Perks », « Gameplay ») pris pour un nom.</summary>
    private static bool IsSectionLabel(string cleaned) =>
        SectionRules.Match(cleaned) is { } section
        && (section.Role != BlockRole.Change
            || (section.Category is { } category && category != Category.Killers
                && cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 3
                && !cleaned.StartsWith("the ", StringComparison.OrdinalIgnoreCase)));

    /// <summary>Signal de renommage d'un nom en tête de ligne ; le nouveau nom devient l'élément, l'ancien un alias daté.</summary>
    public static RenameSignal? Rename(string text)
    {
        if (PerkWas().Match(text) is { Success: true } perk)
        {
            return Signal(perk.Groups["old"].Value, perk.Groups["new"].Value);
        }

        if (RenamedSuffix().Match(text) is { Success: true } renamed)
        {
            return Signal(renamed.Groups["old"].Value, renamed.Groups["new"].Value);
        }

        if (BracketedFormerName().Match(text) is { Success: true } bracketed)
        {
            return Signal(bracketed.Groups["old"].Value, bracketed.Groups["new"].Value);
        }

        if (Formerly().Match(text) is { Success: true } formerly)
        {
            return Signal(formerly.Groups["old"].Value, formerly.Groups["new"].Value);
        }

        if (IsNow().Match(text) is { Success: true } isNow && TitleCase(isNow.Groups["old"].Value) && TitleCase(isNow.Groups["new"].Value))
        {
            return Signal(isNow.Groups["old"].Value, isNow.Groups["new"].Value) is { } signal ? signal with { Sentence = true } : null;
        }

        return NameChangedTo().Match(text) is { Success: true } changed ? Signal(changed.Groups["old"].Value, changed.Groups["new"].Value) : null;
    }

    /// <summary>
    /// Ancien nom en annotation d'une tête réduite au nom (« Sharpened Mount (was Chain Mail Fragment): », 8.1.0 ; « High
    /// Speed Idler Screw (was Pighouse Gloves) », 7.5.0) : les deux noms en majuscules initiales, l'ancien sans chiffre.
    /// Une valeur (« (was 20%) ») ou une rareté (« (was Very Rare) ») n'est pas un ancien nom.
    /// </summary>
    public static RenameSignal? AnnotatedRename(string text) =>
        FormerHead().Match(text.Trim()) is { Success: true } match && TitleCase(match.Groups["new"].Value) && TitleCase(match.Groups["old"].Value)
            ? Signal(match.Groups["old"].Value, match.Groups["new"].Value) is { } signal ? signal with { Annotation = true } : null
            : null;

    private static RenameSignal? Signal(string oldName, string newName)
    {
        var before = FormerNameOf(oldName.Trim());
        var after = Normalize(newName.Trim().TrimEnd('.', ' '));
        return before is null || after is null || string.Equals(before, after, StringComparison.OrdinalIgnoreCase) ? null : new RenameSignal(before, after);
    }

    /// <summary>Nom propre : chaque mot prend une majuscule, hors mots outils (« Down to the Last », « Neither Seen Nor Heard »).</summary>
    private static bool TitleCase(string name) =>
        name.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => char.IsUpper(word[0]) || TitleMinorWords.Contains(word));

    [GeneratedRegex(@"^((?<family>(?:Hex|Boon|Scourge Hook|Invocation|Teamwork)\s*:\s*)?(?<name>[A-Z""'][\w'’""&.\- ]{1,40}?))\s*(?::|\s[-–]\s)\s*\S", RegexOptions.CultureInvariant)]
    private static partial Regex TextPrefix();

    [GeneratedRegex(@"^(new (killer|survivor|map|realm)( perks?)?\s*[:–-]\s*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NewPrefix();

    /// <summary>
    /// Suffixe entre parenthèses : refonte, nouveauté, rareté ou propriétaire en un à trois mots (« (Alan Wake) », 7.5.2 ;
    /// « (The Cenobite) », 9.3.0) ; « : » final toléré (« Deerstalker (Rework): », 9.2.0).
    /// </summary>
    [GeneratedRegex(@"\s*\((rework(ed)?|new( effect| functionality)?|renamed [^)]*|common|uncommon|rare|very rare|ultra rare|visceral|event|[a-z][a-z'’\-]*( [a-z][a-z'’\-]*){0,2})\)\s*:?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Decoration();

    /// <summary>Ancien nom d'une tête nue (« Sharpened Mount (was Chain Mail Fragment): », 8.1.0).</summary>
    [GeneratedRegex(@"\s*\(was [^)]*\)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex FormerValue();

    [GeneratedRegex(@"^(?<new>[A-Z][^:()\[\]]{1,40}?)\s*\(was (?<old>[A-Z][^()\d%]{1,40}?)\)\s*:?$", RegexOptions.CultureInvariant)]
    private static partial Regex FormerHead();

    [GeneratedRegex(@"^(?:The )?(?<name>[A-Z][\w'’\-]*(?: (?:of|the|and|[A-Z][\w'’\-]*)){0,4}) add-?on\b", RegexOptions.CultureInvariant)]
    private static partial Regex AddonSentence();

    [GeneratedRegex(@"^(?:[Aa]dd-?[Oo]n \S[^:]{0,48}:|(?:[A-Z]|""[A-Z][^""]{0,30}"")[^:.""]{0,48}?\s[Aa]dd-?[Oo]n\s*(?::|$))", RegexOptions.CultureInvariant)]
    private static partial Regex AddonMarker();

    [GeneratedRegex(@"^(?:[A-Z][\w'’&.\- ]{1,40}?|""[A-Z][^""]{0,30}"")\s[-–]\s+\S", RegexOptions.CultureInvariant)]
    private static partial Regex DashPrefix();

    /// <summary>
    /// Famille entre guillemets, tiret et variante en majuscules initiales (« "Discipline" - Class III », « "Calm" - Carter's
    /// Notes »), suivie de la fin, de <c>:</c>, d'une annotation ou de la marque <c>add-on</c>.
    /// </summary>
    [GeneratedRegex(@"^(?<name>""[A-Z][^""]{0,30}""\s*[-–]\s*[A-Z][\w'’]*(?: [A-Z][\w'’]*){0,2})(?=\s*$|\s*[:(]|\s+[Aa]dd-?[Oo]n\b)", RegexOptions.CultureInvariant)]
    private static partial Regex QuotedFamilyName();

    [GeneratedRegex(@"^(?<name>[A-Z""][^()]{1,48}?)\s*\((?<owner>[A-Z][\w'’\- ]{1,30})\)\s*:?$", RegexOptions.CultureInvariant)]
    private static partial Regex OwnerSuffix();

    [GeneratedRegex(@"(?:^(?:[Tt]he )?|\b[Tt]he )(?<name>[A-Z][\w'’\-]*(?: (?:of(?: the)?|and|[A-Z][\w'’\-]*)){1,4}) [Aa]dd-?[Oo]n\b(?!s)", RegexOptions.CultureInvariant)]
    private static partial Regex AddonCitation();

    [GeneratedRegex(@"^(add-?on|addon)\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddonPrefix();

    /// <summary>Rareté en tête (« Common – Trick Pouch », 9.5.2) : le nom suit le tiret.</summary>
    [GeneratedRegex(@"^(?:common|uncommon|rare|very rare|ultra rare|visceral|iridescent)\s+[-–]\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RarityPrefix();

    [GeneratedRegex(@"\s*\(?add-?on\)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddonSuffix();

    /// <summary>Verbe ou mot outil en tête, sauf devant un trait d'union (« All-Shaking Thunder ») et sauf les vrais noms qui commencent ainsi (« This Is Not Happening », « Survivor Pudding »).</summary>
    [GeneratedRegex(@"^(added|adds|removed|reworked|changed|increased|decreased|reduced|fixed|updated|improved|new|note|reverted|now|this(?! is not happening\b)|the following|when|while|if|each|all|survivors?(?! pudding\b)|killers?)\b(?!-)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotAName();

    [GeneratedRegex(@"^the [a-z]+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TheSomething();

    [GeneratedRegex(@"^(?<new>[A-Z][^-–:(]{1,40}?)\s[-–]\s.*\b[Pp]erk \(was (?<old>[A-Z][^)]*)\)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex PerkWas();

    [GeneratedRegex(@"^(?<old>[A-Z""'][^:(]{1,40}?)\s*\(renamed (?:to )?(?<new>[^)]+)\)", RegexOptions.CultureInvariant)]
    private static partial Regex RenamedSuffix();

    [GeneratedRegex(@"^(?<old>[A-Z""'][^:]{1,40}?)\s*:\s*name changed to (?<new>[^.]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NameChangedTo();

    [GeneratedRegex(@"^(?<new>[A-Z][^:(]{1,40}?)\s*\(formerly,?\s*[“""'](?<old>[^”""']+)[”""']\)", RegexOptions.CultureInvariant)]
    private static partial Regex Formerly();

    /// <summary>
    /// Ancien nom entre crochets après le nouveau (« Bound by Obsession [Object of Obsession] », 10.2.0), décoration finale
    /// tolérée (« Down to the Last [Sole Survivor] (Rework) »).
    /// </summary>
    [GeneratedRegex(@"^(?<new>[A-Z][^:\[\]()]{1,40}?)\s*\\?\[(?<old>[A-Z][^\]]{1,40})\]\s*(?:\([^)]*\)\s*)?:?$", RegexOptions.CultureInvariant)]
    private static partial Regex BracketedFormerName();

    /// <summary>Ligne entière « Ancien is now Nouveau » (liste des perks renommés de 9.0.0 et 9.4.0).</summary>
    [GeneratedRegex(@"^(?<old>[A-Z][\w'’&:\- ]{1,40}?) is now (?<new>[A-Z][\w'’&:\- ]{1,40}?)\.?$", RegexOptions.CultureInvariant)]
    private static partial Regex IsNow();

    [GeneratedRegex(@"\s*\\?\[[^\]]*\]\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex FormerName();
}
