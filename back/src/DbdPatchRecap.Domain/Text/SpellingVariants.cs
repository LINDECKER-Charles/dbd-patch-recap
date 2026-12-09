using System.Text.RegularExpressions;

namespace DbdPatchRecap.Domain.Text;

/// <summary>
/// Graphies voisines d'un même nom (« Fiz-Spin Soda » et « Fizz-Spin Soda », « Moldy Electrode » et « Mouldy
/// Electrode ») : au plus <see cref="MaxEdits"/> lettres d'écart entre des formes lâches d'au moins
/// <see cref="MinLetters"/> lettres, mêmes numéros (« "Order" - Class I » et « "Order" - Class II » restent distincts).
/// À n'employer qu'entre candidats déjà restreints (même type, même propriétaire) : la tolérance est trop large pour un
/// référentiel entier.
/// </summary>
public static partial class SpellingVariants
{
    public const int MinLetters = 8;

    public const int MaxEdits = 2;

    public static bool Match(string name, string other)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(other);
        var (normalized, otherNormalized) = (NameNormalizer.Normalize(name), NameNormalizer.Normalize(other));
        var (letters, otherLetters) = (NameNormalizer.Loose(normalized), NameNormalizer.Loose(otherNormalized));
        return letters.Length >= MinLetters
            && otherLetters.Length >= MinLetters
            && EditDistance(letters, otherLetters) <= MaxEdits
            && Numerals(normalized).SetEquals(Numerals(otherNormalized));
    }

    private static HashSet<string> Numerals(string normalized) =>
        [.. normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(word => Numeral().IsMatch(word))];

    /// <summary>Distance de Levenshtein, arrêtée dès qu'elle dépasse <see cref="MaxEdits"/>.</summary>
    private static int EditDistance(string left, string right)
    {
        if (Math.Abs(left.Length - right.Length) > MaxEdits)
        {
            return MaxEdits + 1;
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

            if (best > MaxEdits)
            {
                return best;
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }

    /// <summary>Numéro d'un nom normalisé : chiffres ou chiffres romains (« Class III »).</summary>
    [GeneratedRegex(@"^(?:\d+|[ivx]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Numeral();
}
