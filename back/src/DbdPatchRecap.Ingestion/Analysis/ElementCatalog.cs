using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <summary>
/// Référentiel en mémoire pour le rattachement (parseur-steam.md §6, docs/ingestion/referentiel.md) : noms et alias
/// comparés sans accents ni casse, plus les éléments découverts au fil de l'analyse.
/// </summary>
public sealed partial class ElementCatalog
{
    private const int MinVariantLetters = 8;
    private const int MaxVariantEdits = 2;

    private static readonly ElementKind[] KindPriority =
    [
        ElementKind.Killer, ElementKind.Survivor, ElementKind.Perk, ElementKind.Power, ElementKind.Addon, ElementKind.Item,
        ElementKind.Offering, ElementKind.Realm, ElementKind.Map, ElementKind.Mode, ElementKind.System, ElementKind.Chapter,
    ];

    private readonly Dictionary<string, CatalogEntry> entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<CatalogEntry>> byName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<CatalogEntry>> byLooseName = new(StringComparer.Ordinal);
    private readonly List<CatalogEntry> discovered = [];
    private MentionIndex? mentions;

    public ElementCatalog(CatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        foreach (var entry in snapshot.Elements)
        {
            Register(entry);
        }
    }

    /// <summary>Éléments créés pendant l'analyse, absents de l'instantané de départ.</summary>
    public IReadOnlyList<CatalogEntry> Discovered => discovered;

    public IEnumerable<CatalogEntry> Entries => entries.Values;

    public CatalogEntry? Find(string key) => entries.GetValueOrDefault(key);

    /// <summary>
    /// Copie indépendante, découvertes comprises (deuxième passe d'analyse). Chaque ancien nom relevé devient un alias
    /// de l'élément renommé, et l'élément découvert sous cet ancien nom (avant l'annonce du renommage) disparaît.
    /// </summary>
    public ElementCatalog Snapshot(IEnumerable<ElementAliasSignal> renames)
    {
        ArgumentNullException.ThrowIfNull(renames);
        var copy = new Dictionary<string, CatalogEntry>(entries, StringComparer.Ordinal);
        foreach (var rename in renames.DistinctBy(rename => (rename.ElementKey, NameNormalizer.Normalize(rename.Alias))))
        {
            if (!copy.TryGetValue(rename.ElementKey, out var target))
            {
                continue;
            }

            var former = NameNormalizer.Normalize(rename.Alias);
            var formerLoose = LooseName(former);
            // Un add-on d'un autre killer qui porterait l'ancien nom n'est pas l'élément renommé.
            foreach (var stale in copy.Values.Where(entry => entry.Origin == ElementOrigin.Discovered && entry.Key != target.Key
                && entry.Kind == target.Kind && (entry.OwnerKey is null || entry.OwnerKey == target.OwnerKey)
                && LooseName(NameNormalizer.Normalize(entry.Name)) == formerLoose).ToList())
            {
                copy.Remove(stale.Key);
            }

            if (!target.Aliases.Any(alias => NameNormalizer.Normalize(alias) == former))
            {
                copy[target.Key] = target with { Aliases = [.. target.Aliases, rename.Alias] };
            }
        }

        return new ElementCatalog(new CatalogSnapshot([.. copy.Values]));
    }

    /// <summary>
    /// Élément dont le nom ou un alias vaut exactement <paramref name="name"/> (accents, casse et « The » initial ignorés),
    /// sinon dont la forme lâche est la même (<see cref="LooseName"/> : « Bloodrush » = « Blood Rush », « Hangman's Trick »
    /// = « Scourge Hook: Hangman's Trick »). À égalité : le propriétaire attendu, puis le type attendu, puis l'ordre
    /// <see cref="KindPriority"/>. Les chapitres ne répondent qu'à une demande explicite.
    /// </summary>
    public CatalogEntry? Resolve(string name, ElementKind? kind = null, string? ownerKey = null)
    {
        var normalized = NameNormalizer.Normalize(name);
        if (normalized.Length == 0)
        {
            return null;
        }

        var variants = normalized.StartsWith("the ", StringComparison.Ordinal) ? [normalized, normalized[4..]] : new[] { normalized, $"the {normalized}" };
        var candidates = Candidates(variants, byName, kind);
        if (candidates.Count == 0)
        {
            candidates = Candidates(variants.Select(LooseName), byLooseName, kind);
        }

        return candidates.Count == 0
            ? null
            : candidates
                .OrderByDescending(entry => ownerKey is not null && entry.OwnerKey == ownerKey)
                .ThenByDescending(entry => kind is not null && entry.Kind == kind)
                .ThenBy(entry => Array.IndexOf(KindPriority, entry.Kind))
                .ThenBy(entry => entry.Origin)
                .ThenBy(entry => entry.Key, StringComparer.Ordinal)
                .First();
    }

    /// <summary>
    /// Personnage d'un type donné dont le nom prolonge <paramref name="name"/> (« New Survivor: Aurora »), ou que
    /// <paramref name="name"/> prolonge (« New Survivor: Michonne Grimes » pour « Michonne »), s'il est le seul.
    /// </summary>
    public CatalogEntry? ResolveByFirstName(string name, ElementKind kind)
    {
        var normalized = NameNormalizer.Normalize(name);
        if (normalized.Length == 0)
        {
            return null;
        }

        var matches = entries.Values
            .Where(entry => entry.Kind == kind && NameNormalizer.Normalize(entry.Name) is var known && known.Length > 0
                && (known.StartsWith(normalized + " ", StringComparison.Ordinal) || normalized.StartsWith(known + " ", StringComparison.Ordinal)))
            .Take(2)
            .ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    /// <summary>Crée (ou retrouve) un élément absent du référentiel, sous une clé <c>{kind}:{slug}</c> stable.</summary>
    public CatalogEntry Discover(string name, ElementKind kind, Role? role, string? ownerKey)
    {
        var slug = Slug(name);
        var key = ElementKey.Of(kind, slug);
        if (entries.TryGetValue(key, out var existing))
        {
            if (existing.OwnerKey == ownerKey || ownerKey is null || kind != ElementKind.Addon)
            {
                return existing;
            }

            // Même nom d'add-on chez deux killers : la clé porte le propriétaire, comme pour les perks du référentiel.
            key = ElementKey.Of(kind, $"{slug}--{ElementKey.SlugOf(ownerKey)}");
            if (entries.TryGetValue(key, out existing))
            {
                return existing;
            }
        }

        if (SpellingVariant(name, kind, ownerKey) is { } variant)
        {
            return variant;
        }

        var entry = new CatalogEntry(key, kind, name, role, ownerKey, ElementOrigin.Discovered, []);
        Register(entry);
        discovered.Add(entry);
        return entry;
    }

    /// <summary>
    /// Add-on déjà découvert chez le même killer sous une graphie voisine (« Fiz-Spin Soda » pour « Fizz-Spin Soda »,
    /// « Waiting for You to Watch » pour « Waiting for You Watch », 7.4.0) : au plus deux lettres d'écart entre des noms
    /// d'au moins huit, mêmes numéros (« "Order" - Class I » et « "Order" - Class II » restent deux add-ons). Le premier
    /// découvert garde sa clé et son nom.
    /// </summary>
    private CatalogEntry? SpellingVariant(string name, ElementKind kind, string? ownerKey)
    {
        var letters = LooseName(NameNormalizer.Normalize(name));
        if (kind != ElementKind.Addon || ownerKey is null || letters.Length < MinVariantLetters)
        {
            return null;
        }

        var numerals = Numerals(name);
        return entries.Values
            .Where(entry => entry is { Origin: ElementOrigin.Discovered } && entry.Kind == kind && entry.OwnerKey == ownerKey)
            .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .FirstOrDefault(entry => LooseName(NameNormalizer.Normalize(entry.Name)) is { Length: >= MinVariantLetters } known
                && EditDistance(letters, known) <= MaxVariantEdits
                && Numerals(entry.Name).SetEquals(numerals));
    }

    private static HashSet<string> Numerals(string name) =>
        [.. NameNormalizer.Normalize(name).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(word => Numeral().IsMatch(word))];

    /// <summary>Distance de Levenshtein, arrêtée dès qu'elle dépasse <see cref="MaxVariantEdits"/>.</summary>
    private static int EditDistance(string left, string right)
    {
        if (Math.Abs(left.Length - right.Length) > MaxVariantEdits)
        {
            return MaxVariantEdits + 1;
        }

        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];
        for (var column = 0; column <= right.Length; column++)
        {
            previous[column] = column;
        }

        for (var row = 1; row <= left.Length; row++)
        {
            current[0] = row;
            var best = row;
            for (var column = 1; column <= right.Length; column++)
            {
                var substitution = previous[column - 1] + (left[row - 1] == right[column - 1] ? 0 : 1);
                current[column] = Math.Min(substitution, Math.Min(previous[column], current[column - 1]) + 1);
                best = Math.Min(best, current[column]);
            }

            if (best > MaxVariantEdits)
            {
                return best;
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }

    /// <summary>
    /// Donne un propriétaire (s'il est connu) et un rôle à un élément découvert sans propriétaire ; un élément du référentiel
    /// ou qui a déjà son propriétaire reste tel quel.
    /// </summary>
    public CatalogEntry Adopt(CatalogEntry entry, string? ownerKey, Role role)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.Origin != ElementOrigin.Discovered || entry.OwnerKey is not null || !entries.ContainsKey(entry.Key)
            || (ownerKey is null && entry.Role == role))
        {
            return entry;
        }

        var owned = entry with { OwnerKey = ownerKey, Role = role };
        entries[entry.Key] = owned;
        foreach (var list in byName.Values.Concat(byLooseName.Values))
        {
            var index = list.IndexOf(entry);
            if (index >= 0)
            {
                list[index] = owned;
            }
        }

        if (discovered.IndexOf(entry) is var position and >= 0)
        {
            discovered[position] = owned;
        }

        mentions = null;
        return owned;
    }

    /// <summary>Éléments cités dans un texte libre (lien faible) : plus long nom d'abord, casse du texte respectée.</summary>
    public IEnumerable<CatalogEntry> FindMentions(string text) => (mentions ??= new MentionIndex(entries.Values)).Find(text);

    /// <summary>Éléments dont le nom complet (au moins deux mots) figure dans un libellé de titre, casse ignorée.</summary>
    public IEnumerable<CatalogEntry> FindInLabel(string label) => (mentions ??= new MentionIndex(entries.Values)).FindInLabel(label);

    /// <summary>
    /// Killer qu'un libellé de titre nomme par sa forme sans « The », en majuscules, possessif admis (« UX - Singularity's
    /// Podding and Controlling », « UX - Knight Guard's Chase », 8.1.0), s'il est le seul : seul un titre l'autorise, la
    /// forme nue étant ailleurs trop souvent un mot courant (« Unknown », « Spirit », « Blight »).
    /// </summary>
    public CatalogEntry? FindKillerByShortName(string label) => (mentions ??= new MentionIndex(entries.Values)).FindShortKiller(label);

    /// <summary>Règle de slug du référentiel (<c>build_catalog_seed.py</c>) : ASCII, non-alphanumériques → tiret, minuscules.</summary>
    public static string Slug(string text)
    {
        var ascii = new StringBuilder(text.Length);
        foreach (var character in text.Normalize(NormalizationForm.FormKD))
        {
            if (character < 128)
            {
                ascii.Append(character);
            }
        }

        var slug = NonAlphanumeric().Replace(ascii.ToString(), "-").Trim('-').ToLowerInvariant();
        return slug.Length == 0 ? "sans-nom" : slug;
    }

    /// <summary>
    /// Forme lâche d'un nom normalisé : sans famille de perk en tête (Hex, Boon, Scourge Hook, Invocation, Teamwork) ni
    /// espaces. Elle ne sert qu'à défaut de correspondance exacte, pour les écarts d'écriture entre référentiel et notes.
    /// </summary>
    public static string LooseName(string normalized) =>
        PerkFamilyPrefix().Replace(normalized, string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal);

    private static List<CatalogEntry> Candidates(IEnumerable<string> names, Dictionary<string, List<CatalogEntry>> index, ElementKind? kind) =>
        [.. names
            .SelectMany(name => index.GetValueOrDefault(name) ?? [])
            .Where(entry => entry.Kind != ElementKind.Chapter || kind == ElementKind.Chapter)
            .Distinct()];

    private void Register(CatalogEntry entry)
    {
        entries[entry.Key] = entry;
        foreach (var name in entry.Aliases.Prepend(entry.Name))
        {
            var normalized = NameNormalizer.Normalize(name);
            if (normalized.Length == 0)
            {
                continue;
            }

            Index(byName, normalized, entry);
            Index(byLooseName, LooseName(normalized), entry);
        }

        mentions = null;
    }

    private static void Index(Dictionary<string, List<CatalogEntry>> index, string name, CatalogEntry entry)
    {
        if (name.Length == 0)
        {
            return;
        }

        if (!index.TryGetValue(name, out var list))
        {
            index[name] = list = [];
        }

        if (!list.Contains(entry))
        {
            list.Add(entry);
        }
    }

    [GeneratedRegex(@"[^A-Za-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonAlphanumeric();

    [GeneratedRegex(@"^(?:hex|boon|scourge hook|invocation|teamwork) ", RegexOptions.CultureInvariant)]
    private static partial Regex PerkFamilyPrefix();

    /// <summary>Numéro d'un nom normalisé : chiffres ou chiffres romains (« Class III »).</summary>
    [GeneratedRegex(@"^(?:\d+|[ivx]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Numeral();

    /// <summary>Recherche par mots : chaque nom est une suite de mots sans accents, indexée par son premier mot.</summary>
    private sealed class MentionIndex
    {
        private const int MinimumLength = 4;

        private readonly Dictionary<string, List<(string[] Words, CatalogEntry Entry, bool Bare, bool Exclaimed)>> byFirstWord = new(StringComparer.Ordinal);

        public MentionIndex(IEnumerable<CatalogEntry> entries)
        {
            foreach (var entry in entries.Where(entry => entry.Kind != ElementKind.Chapter))
            {
                foreach (var name in entry.Aliases.Prepend(entry.Name).Distinct(StringComparer.Ordinal))
                {
                    var words = Words(name).Select(word => word.Folded).ToArray();
                    if (words.Length == 0 || name.Length < MinimumLength)
                    {
                        continue;
                    }

                    // « Nurse », « Unknown », « First » : la forme nue d'un killer n'est retenue qu'en titre entier.
                    var bare = entry.Kind == ElementKind.Killer && !string.Equals(name, entry.Name, StringComparison.Ordinal)
                        && entry.Name.EndsWith(name, StringComparison.OrdinalIgnoreCase);

                    // « Wake Up! » se cite avec son « ! » : sans lui, c'est l'action de The Nightmare (« the Wake Up
                    // interaction », 8.5.0) ou un réglage (« Killer Wake Up time », 8.1.0). Un nom tout en capitales
                    // (« THWACK! », « ONE-TWO-THREE-FOUR! ») reste reconnaissable sans.
                    var exclaimed = name.TrimEnd().EndsWith('!') && name.Any(char.IsLower);
                    Add(words, entry, bare, exclaimed);

                    // « Pain Resonance » cite « Scourge Hook: Pain Resonance » : forme sans famille, d'au moins deux mots.
                    var joined = string.Join(' ', words);
                    var unprefixed = PerkFamilyPrefix().Replace(joined, string.Empty);
                    if (unprefixed.Length < joined.Length && unprefixed.Split(' ') is { Length: >= 2 } rest)
                    {
                        Add(rest, entry, false, exclaimed);
                    }
                }
            }

            foreach (var list in byFirstWord.Values)
            {
                list.Sort((left, right) => right.Words.Length.CompareTo(left.Words.Length));
            }
        }

        private void Add(string[] words, CatalogEntry entry, bool bare, bool exclaimed)
        {
            if (!byFirstWord.TryGetValue(words[0], out var list))
            {
                byFirstWord[words[0]] = list = [];
            }

            list.Add((words, entry, bare, exclaimed));
        }

        public IEnumerable<CatalogEntry> Find(string text)
        {
            var words = Words(text);
            for (var index = 0; index < words.Count;)
            {
                var hit = Match(words, index, caseSensitive: true);
                if (hit is { } found)
                {
                    yield return found.Entry;
                    index += found.Length;
                }
                else
                {
                    index++;
                }
            }
        }

        public IEnumerable<CatalogEntry> FindInLabel(string label)
        {
            var words = Words(label);
            for (var index = 0; index < words.Count; index++)
            {
                if (Match(words, index, caseSensitive: false) is { } found && found.Length >= 2)
                {
                    yield return found.Entry;
                    index += found.Length - 1;
                }
            }
        }

        public CatalogEntry? FindShortKiller(string label)
        {
            var words = Words(label);
            var found = new HashSet<CatalogEntry>();
            for (var index = 0; index < words.Count; index++)
            {
                foreach (var (nameWords, entry, _, _) in byFirstWord.GetValueOrDefault(words[index].Folded) ?? [])
                {
                    if (entry.Kind == ElementKind.Killer && index + nameWords.Length <= words.Count && Matches(words, index, nameWords)
                        && words.Skip(index).Take(nameWords.Length).All(word => char.IsUpper(word.First)))
                    {
                        found.Add(entry);
                    }
                }
            }

            return found.Count == 1 ? found.First() : null;
        }

        private (CatalogEntry Entry, int Length)? Match(List<Word> words, int index, bool caseSensitive)
        {
            if (!byFirstWord.TryGetValue(words[index].Folded, out var candidates))
            {
                return null;
            }

            foreach (var (nameWords, entry, bare, exclaimed) in candidates)
            {
                if (bare || index + nameWords.Length > words.Count || !Matches(words, index, nameWords)
                    || (exclaimed && !words[index + nameWords.Length - 1].Exclaimed))
                {
                    continue;
                }

                if (caseSensitive && !Capitalized(words, index, nameWords))
                {
                    continue;
                }

                return (entry, nameWords.Length);
            }

            return null;
        }

        private static bool Matches(List<Word> words, int index, string[] nameWords)
        {
            for (var offset = 0; offset < nameWords.Length; offset++)
            {
                if (!string.Equals(words[index + offset].Folded, nameWords[offset], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        // Un nom cité dans une phrase garde sa majuscule (« Dead Hard », « the Nurse ») ; un nom d'un seul mot
        // en début de ligne est trop souvent un mot ordinaire (« Hope », « Distortion ») pour être retenu.
        private static bool Capitalized(List<Word> words, int index, string[] nameWords)
        {
            var significant = nameWords.Length > 1 && nameWords[0] == "the" ? index + 1 : index;
            return char.IsUpper(words[significant].First) && (nameWords.Length > 1 || index > 0);
        }

        private static List<Word> Words(string text)
        {
            var words = new List<Word>();
            var folded = new StringBuilder();
            var first = '\0';
            foreach (var character in text.Normalize(NormalizationForm.FormKD))
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(character);
                if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark)
                {
                    continue;
                }

                if (char.IsLetterOrDigit(character))
                {
                    first = folded.Length == 0 ? character : first;
                    folded.Append(char.ToLowerInvariant(character));
                    continue;
                }

                if (folded.Length > 0)
                {
                    words.Add(new Word(folded.ToString(), first, character == '!'));
                    folded.Clear();
                }

                // Même lecture que NameNormalizer : « Barbecue & Chili » cite « Barbecue and Chili ».
                if (character == '&')
                {
                    words.Add(new Word(NameNormalizer.Ampersand, character, false));
                }
            }

            if (folded.Length > 0)
            {
                words.Add(new Word(folded.ToString(), first, false));
            }

            return words;
        }

        /// <param name="Exclaimed">Le mot est suivi d'un « ! ».</param>
        private readonly record struct Word(string Folded, char First, bool Exclaimed);
    }
}
