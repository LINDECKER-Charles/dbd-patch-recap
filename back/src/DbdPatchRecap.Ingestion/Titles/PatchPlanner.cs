using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Titles;

/// <summary>Annonce classée, avec ce que la planification doit savoir de son contenu.</summary>
/// <param name="ChangeLineCount">Lignes de changement de la note (complétude, §2.1).</param>
/// <param name="AnnouncesNewCharacter">Un titre de la note annonce un nouveau killer ou survivant (type chapitre, §1.4).</param>
public sealed record PlannedNote(ArchivedNote Note, TitleClassification Title, int ChangeLineCount, bool AnnouncesNewCharacter);

/// <summary>
/// Rattachement des notes aux patchs sur toute l'archive (parseur-steam.md §1.7), indépendant de l'ordre d'analyse :
/// une note principale par (version, canal) — la plus ancienne qui la cite —, les autres en hotfix ou information de
/// sortie ; une annonce PTB-to-Live rejoint le patch live <c>X.Y.0</c> publié le même jour ou après. Les métadonnées
/// d'un patch (type, nom, date, complétude) viennent de sa note principale et sont portées par toutes ses notes. Une
/// version que les titres ne citent qu'en second (6.1.2 dans « 6.1.2/6.1.3 ») n'a pas de patch propre : la note la publie
/// avec la version principale, sans séparer leurs changements, et la fusionne donc dans celle-ci.
/// </summary>
public static partial class PatchPlanner
{
    public static IReadOnlyDictionary<long, IReadOnlyList<ParsedPatch>> Plan(IReadOnlyList<PlannedNote> notes, ElementCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(notes);
        ArgumentNullException.ThrowIfNull(catalog);

        var citations = notes
            .Where(note => note.Title.Class is NoteClass.Live or NoteClass.Ptb)
            .SelectMany(note => note.Title.Versions.Distinct().Select(version =>
                (Key: new PatchKey(version, ChannelOf(note.Title.Class)), Note: note, Secondary: version != note.Title.Versions[0])))
            .GroupBy(citation => citation.Key)
            .Where(group => group.Any(citation => !citation.Secondary))
            .ToDictionary(
                group => group.Key,
                group => group.Select(citation => citation.Note).OrderBy(note => note.Note.PublishedAt).ThenBy(note => NumericId(note.Note.ExternalId)).First());

        var metadata = citations.ToDictionary(pair => pair.Key, pair => Describe(pair.Key, pair.Value, citations, catalog));
        var plan = new Dictionary<long, IReadOnlyList<ParsedPatch>>();
        foreach (var note in notes)
        {
            var patches = note.Title.Class switch
            {
                NoteClass.Live or NoteClass.Ptb => Cited(note, citations, metadata),
                NoteClass.PtbToLive => PtbToLive(note, metadata),
                _ => [],
            };
            if (patches.Count > 0)
            {
                plan[note.Note.Id] = patches;
            }
        }

        return plan;
    }

    private static List<ParsedPatch> Cited(PlannedNote note, Dictionary<PatchKey, PlannedNote> mains, Dictionary<PatchKey, PatchMetadata> metadata)
    {
        var channel = ChannelOf(note.Title.Class);
        var primary = note.Title.Versions[0];
        return
        [
            .. note.Title.Versions.Distinct().Where(version => mains.ContainsKey(new PatchKey(version, channel))).Select(version =>
            {
                var key = new PatchKey(version, channel);
                var kind = mains[key].Note.Id == note.Note.Id ? NoteKind.Main : SecondaryKind(note.Note.Title);
                return metadata[key].ToParsed(kind, version == primary);
            }),
        ];
    }

    /// <summary>Version du titre si elle a une note live, sinon premier <c>X.Y.0</c> live publié le même jour ou après (vérifié 14/14).</summary>
    private static List<ParsedPatch> PtbToLive(PlannedNote note, Dictionary<PatchKey, PatchMetadata> metadata)
    {
        var published = UtcDate(note.Note.PublishedAt);
        var target = note.Title.Versions
            .Select(version => new PatchKey(version, Channel.Live))
            .FirstOrDefault(metadata.ContainsKey);
        target ??= metadata
            .Where(pair => pair.Key.Channel == Channel.Live && pair.Key.Version is { Patch: 0, Suffix: null } && pair.Value.ReleasedOn >= published)
            .OrderBy(pair => pair.Value.ReleasedOn)
            .ThenBy(pair => pair.Key.Version)
            .Select(pair => pair.Key)
            .FirstOrDefault();
        return target is null ? [] : [metadata[target].ToParsed(NoteKind.PtbToLive, primary: true)];
    }

    private static PatchMetadata Describe(PatchKey key, PlannedNote main, Dictionary<PatchKey, PlannedNote> mains, ElementCatalog catalog)
    {
        var releasedOn = UtcDate(main.Note.PublishedAt);
        var complete = Completeness.IsComplete(key.Version, main.Note.Content, main.ChangeLineCount);
        if (key.Channel == Channel.Ptb)
        {
            return new PatchMetadata(key, PatchType.Ptb, main.Title.Name, null, releasedOn, complete);
        }

        var title = main.Note.Title;
        var name = main.Title.Name;
        var type = TitleClassifier.LiveType(title, key.Version, name);
        var provisional = type == PatchType.MidChapter && name is null && !TitleClassifier.MentionsMidChapter(title);
        var chapter = type == PatchType.Chapter ? ChapterNamed(catalog, name) ?? ChapterReleasedOn(catalog, releasedOn)
            : provisional ? ChapterReleasedOn(catalog, releasedOn)
            : null;
        if (provisional)
        {
            type = ProvisionalType(key, main, mains, chapter);
            name = type == PatchType.Chapter ? chapter?.Name : null;
        }

        return new PatchMetadata(key, type, name, type == PatchType.Chapter ? chapter?.ChapterNumber : null, releasedOn, complete);
    }

    /// <summary>
    /// Type d'un <c>X.Y.0</c> sans marqueur ni nom (§1.4) : mi-chapitre si sa PTB l'annonce ainsi ; chapitre si un
    /// chapitre du référentiel sort le même jour ou si un titre de la note annonce un nouveau personnage ; sinon
    /// mi-chapitre.
    /// </summary>
    private static PatchType ProvisionalType(PatchKey key, PlannedNote main, Dictionary<PatchKey, PlannedNote> mains, CatalogEntry? chapterSameDay)
    {
        if (mains.TryGetValue(key with { Channel = Channel.Ptb }, out var ptb) && TitleClassifier.MentionsMidChapter(ptb.Note.Title))
        {
            return PatchType.MidChapter;
        }

        return chapterSameDay is not null || main.AnnouncesNewCharacter ? PatchType.Chapter : PatchType.MidChapter;
    }

    private static CatalogEntry? ChapterNamed(ElementCatalog catalog, string? name)
    {
        if (name is null)
        {
            return null;
        }

        var normalized = NameNormalizer.Normalize(name);
        return Chapters(catalog).FirstOrDefault(chapter =>
            NameNormalizer.Normalize(chapter.Name) == normalized || chapter.Aliases.Any(alias => NameNormalizer.Normalize(alias) == normalized));
    }

    /// <summary>Chapitre du référentiel sorti le jour du patch (un jour d'écart toléré : fuseau de la date indicative).</summary>
    private static CatalogEntry? ChapterReleasedOn(ElementCatalog catalog, DateOnly releasedOn) =>
        Chapters(catalog)
            .Where(chapter => chapter.ReleaseDate is { } date && Math.Abs(date.DayNumber - releasedOn.DayNumber) <= 1)
            .OrderBy(chapter => Math.Abs(chapter.ReleaseDate!.Value.DayNumber - releasedOn.DayNumber))
            .FirstOrDefault();

    private static IEnumerable<CatalogEntry> Chapters(ElementCatalog catalog) =>
        catalog.Entries.Where(entry => entry.Kind == ElementKind.Chapter && entry.ChapterNumber is not null).OrderBy(entry => entry.Key, StringComparer.Ordinal);

    private static NoteKind SecondaryKind(string title) =>
        ReleaseInformation().IsMatch(title) && !PatchNotes().IsMatch(title) ? NoteKind.ReleaseInfo : NoteKind.Hotfix;

    private static Channel ChannelOf(NoteClass noteClass) => noteClass == NoteClass.Ptb ? Channel.Ptb : Channel.Live;

    private static DateOnly UtcDate(DateTimeOffset instant) => DateOnly.FromDateTime(instant.UtcDateTime);

    private static BigInteger NumericId(string externalId) =>
        BigInteger.TryParse(externalId, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : BigInteger.MinusOne;

    [GeneratedRegex(@"release information", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReleaseInformation();

    [GeneratedRegex(@"patch notes?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PatchNotes();

    private sealed record PatchKey(GameVersion Version, Channel Channel);

    private sealed record PatchMetadata(PatchKey Key, PatchType Type, string? Name, string? ChapterNumber, DateOnly ReleasedOn, bool Complete)
    {
        public ParsedPatch ToParsed(NoteKind kind, bool primary) =>
            new(Key.Version, Key.Channel, Type, Name, ChapterNumber, ReleasedOn, Complete, kind, primary);
    }
}
