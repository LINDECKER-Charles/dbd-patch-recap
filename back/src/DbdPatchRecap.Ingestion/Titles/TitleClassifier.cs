using System.Text.RegularExpressions;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Titles;

/// <summary>
/// Classe, versions, type et nom d'une annonce d'après son seul titre (parseur-steam.md §1.3 à §1.5).
/// Le type d'une version <c>X.Y.0</c> sans marqueur ni nom reste provisoire (<see cref="PatchType.MidChapter"/>) :
/// la planification le confirme avec la PTB de même version et les titres de la note (§1.4).
/// </summary>
public sealed partial class TitleClassifier : ITitleClassifier
{
    public TitleClassification Classify(ArchivedNote note)
    {
        ArgumentNullException.ThrowIfNull(note);
        return Classify(note.Title);
    }

    public static TitleClassification Classify(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        var trimmed = title.Trim();
        var cited = GameVersion.FindAll(trimmed);
        IReadOnlyList<GameVersion> versions = cited.Count == 0 ? [] : [cited.Max(), .. cited.Where(version => version != cited.Max())];

        if (PtbToLive().IsMatch(trimmed) || DeveloperUpdatePtb().IsMatch(trimmed))
        {
            return new TitleClassification(NoteClass.PtbToLive, versions, null, PtbToLiveName(trimmed));
        }

        if (DeveloperUpdate().IsMatch(trimmed))
        {
            return new TitleClassification(NoteClass.DevUpdate, versions, null, null);
        }

        if (versions.Count == 0 || NotANote().IsMatch(trimmed))
        {
            return new TitleClassification(NoteClass.Other, versions, null, null);
        }

        var name = ChapterName(trimmed);
        return Ptb().IsMatch(trimmed)
            ? new TitleClassification(NoteClass.Ptb, versions, PatchType.Ptb, name)
            : new TitleClassification(NoteClass.Live, versions, LiveType(trimmed, versions[0], name), name);
    }

    /// <summary>Le titre signale un mid-chapter (sert au type d'une note live d'après sa PTB).</summary>
    public static bool MentionsMidChapter(string title) => MidChapter().IsMatch(title);

    /// <summary>Type d'une version live citée par un titre (un titre à plusieurs versions les type une à une).</summary>
    public static PatchType LiveType(string title, GameVersion version, string? name)
    {
        ArgumentNullException.ThrowIfNull(title);
        if (Backend().IsMatch(title))
        {
            return PatchType.Backend;
        }

        if (Hotfix().IsMatch(title))
        {
            return PatchType.Hotfix;
        }

        if (Bugfix().IsMatch(title))
        {
            return PatchType.Bugfix;
        }

        if (version.Suffix is not null)
        {
            return PatchType.Hotfix;
        }

        if (version.Patch != 0)
        {
            return PatchType.Bugfix;
        }

        return MidChapter().IsMatch(title) || name is null ? PatchType.MidChapter : PatchType.Chapter;
    }

    /// <summary>Nom de chapitre : seulement dans un titre à barre verticale, premier segment qui reste une fois les libellés retirés.</summary>
    private static string? ChapterName(string title)
    {
        if (!title.Contains('|', StringComparison.Ordinal))
        {
            return null;
        }

        foreach (var segment in title.Split('|'))
        {
            var candidate = NameLabels().Replace(VersionToken().Replace(segment.Trim(), string.Empty), string.Empty);
            candidate = Spaces().Replace(candidate, " ").Trim(' ', '.', ':', '-', '–', '/');
            if (candidate.Length == 0
                || candidate.StartsWith('(')
                || !candidate.Any(char.IsAsciiLetter)
                || NowLive().IsMatch(candidate)
                || FillerOnly().IsMatch(candidate))
            {
                continue;
            }

            return candidate;
        }

        return null;
    }

    private static string? PtbToLiveName(string title)
    {
        if (DeveloperUpdatePtb().Match(title) is { Success: true } developer)
        {
            return developer.Groups["name"].Value.Trim();
        }

        return AfterSeparator().Match(title) is { Success: true } named ? named.Groups["name"].Value.Trim() : null;
    }

    [GeneratedRegex(@"PTB[\s-]*to[\s-]*Live", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PtbToLive();

    [GeneratedRegex(@"^\s*Developer Update\s*\|\s*(?<name>.+?)\s+PTB\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DeveloperUpdatePtb();

    [GeneratedRegex(@"^\s*(Developer Update|Dev Update|Design Preview|Dev Message)\b|\|\s*Developer Update\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DeveloperUpdate();

    [GeneratedRegex(@"Patch Notes Preview|Release by Timezones|Steam test build|Survey|infrastructure test|is now closed", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotANote();

    [GeneratedRegex(@"\b(PTB|Public Test(ing| Build)|Player Test Build)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Ptb();

    [GeneratedRegex(@"backend", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Backend();

    [GeneratedRegex(@"hot\s*fix", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Hotfix();

    [GeneratedRegex(@"bug\s*fix", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Bugfix();

    [GeneratedRegex(@"mid[\s-]*chapter", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MidChapter();

    [GeneratedRegex(@"(?<![\d.])\d{1,2}\.\d{1,2}\.\d{1,2}[a-zA-Z]?(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex VersionToken();

    [GeneratedRegex(@"\b(PTB|Public Test Build|Player Test Build|Patch Notes?|Release Information|Update|Mid-?Chapter|Bug ?fix(?: Patch)?|Hotfix|Backend|All you need to know)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NameLabels();

    [GeneratedRegex(@"now live|is live", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NowLive();

    [GeneratedRegex(@"^(the|dead by daylight|chapter|patch|notes?|and|&|\s)+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FillerOnly();

    [GeneratedRegex(@"[|:]\s*(?<name>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex AfterSeparator();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
