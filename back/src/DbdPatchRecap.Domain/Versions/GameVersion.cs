using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DbdPatchRecap.Domain.Versions;

/// <summary>
/// Version de Dead by Daylight telle que publiée (<c>10.2.2b</c>), suffixe normalisé en minuscule.
/// Ordre : (majeure, mineure, correctif, suffixe), une version sans suffixe précède ses suffixes.
/// </summary>
public readonly partial record struct GameVersion : IComparable<GameVersion>
{
    private const int MaxComponent = 99;

    public GameVersion(int major, int minor, int patch, char? suffix = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(major);
        ArgumentOutOfRangeException.ThrowIfNegative(minor);
        ArgumentOutOfRangeException.ThrowIfNegative(patch);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(major, MaxComponent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minor, MaxComponent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(patch, MaxComponent);
        if (suffix is { } letter && !char.IsAsciiLetter(letter))
        {
            throw new ArgumentOutOfRangeException(nameof(suffix), suffix, "Le suffixe d'une version est une lettre ASCII.");
        }

        Major = major;
        Minor = minor;
        Patch = patch;
        Suffix = suffix is { } value ? char.ToLowerInvariant(value) : null;
    }

    public int Major { get; }

    public int Minor { get; }

    public int Patch { get; }

    public char? Suffix { get; }

    /// <summary>Entier dont l'ordre est celui des versions ; stocké en <c>patches.version_sort</c>.</summary>
    public long SortKey => (Major * 1_000_000L) + (Minor * 10_000L) + (Patch * 100L) + (Suffix is { } letter ? letter - 'a' + 1 : 0);

    public static GameVersion Parse(string text) =>
        TryParse(text, out var version)
            ? version
            : throw new FormatException($"'{text}' n'est pas une version de la forme 10.2.2b.");

    public static bool TryParse([NotNullWhen(true)] string? text, out GameVersion version)
    {
        version = default;
        if (text is null)
        {
            return false;
        }

        var match = ExactPattern().Match(text);
        if (!match.Success)
        {
            return false;
        }

        version = FromMatch(match);
        return true;
    }

    /// <summary>Toutes les versions citées dans un texte (titre d'annonce), dans l'ordre, sans doublon.</summary>
    public static IReadOnlyList<GameVersion> FindAll(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. EmbeddedPattern().Matches(text).Select(FromMatch).Distinct()];
    }

    public int CompareTo(GameVersion other) => SortKey.CompareTo(other.SortKey);

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}{Suffix}");

    public static bool operator <(GameVersion left, GameVersion right) => left.CompareTo(right) < 0;

    public static bool operator <=(GameVersion left, GameVersion right) => left.CompareTo(right) <= 0;

    public static bool operator >(GameVersion left, GameVersion right) => left.CompareTo(right) > 0;

    public static bool operator >=(GameVersion left, GameVersion right) => left.CompareTo(right) >= 0;

    private static GameVersion FromMatch(Match match) =>
        new(
            int.Parse(match.Groups["major"].ValueSpan, CultureInfo.InvariantCulture),
            int.Parse(match.Groups["minor"].ValueSpan, CultureInfo.InvariantCulture),
            int.Parse(match.Groups["patch"].ValueSpan, CultureInfo.InvariantCulture),
            match.Groups["suffix"].Success ? match.Groups["suffix"].Value[0] : null);

    [GeneratedRegex(@"^\s*(?<major>\d{1,2})\.(?<minor>\d{1,2})\.(?<patch>\d{1,2})(?<suffix>[a-zA-Z])?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex ExactPattern();

    // Règle du parseur (docs/ingestion/parseur-steam.md §1.2) : pas de chiffre ni de point avant, pas de chiffre après.
    [GeneratedRegex(@"(?<![\d.])(?<major>\d{1,2})\.(?<minor>\d{1,2})\.(?<patch>\d{1,2})(?<suffix>[a-zA-Z])?(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedPattern();
}
