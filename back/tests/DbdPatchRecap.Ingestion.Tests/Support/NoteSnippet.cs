using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Tests.Support;

/// <summary>Extrait de note live analysé seul, avec le référentiel réel : règles d'un bloc sans le reste de l'archive.</summary>
internal static class NoteSnippet
{
    /// <param name="liveStateLengths">Dernier état live connu par élément (<see cref="ParseContext.LiveStateLengths"/>).</param>
    /// <param name="discovered">Éléments découverts par d'autres notes de l'archive, ajoutés au référentiel réel.</param>
    public static ParsedNote Parse(string content, IReadOnlyDictionary<string, int>? liveStateLengths = null, IReadOnlyList<CatalogEntry>? discovered = null)
    {
        var patch = new ParsedPatch(GameVersion.Parse("6.1.0"), Channel.Live, PatchType.MidChapter, null, null, new DateOnly(2022, 7, 12), true, NoteKind.Main, true);
        var catalog = discovered is null ? SeedCatalog.Create() : new ElementCatalog(new CatalogSnapshot([.. SeedCatalog.Snapshot.Elements, .. discovered]));
        var context = new ParseContext(catalog, NoteClass.Live, [patch], new HashSet<string>())
        {
            LiveStateLengths = liveStateLengths ?? new Dictionary<string, int>(),
        };
        var note = new ArchivedNote(1, SourceKind.Steam, "1", "6.1.0 | Mid-Chapter", null, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, content, "sha", []);
        return new NoteParser().Parse(note, context);
    }
}
