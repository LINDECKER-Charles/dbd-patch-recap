using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Tests.Support;

/// <summary>Les annonces de <c>Fixtures/steam</c> analysées comme une archive, avec le référentiel réel.</summary>
internal static class FixtureArchive
{
    private static readonly Lazy<Dictionary<string, NoteOutcome>> Outcomes = new(Analyze);

    public static NoteOutcome Outcome(string fixture) => Outcomes.Value[fixture];

    public static ParsedNote Parsed(string fixture) =>
        Outcome(fixture).Parsed ?? throw new InvalidOperationException($"{fixture} : {Outcome(fixture).Error}");

    /// <summary>Texte de la note dans l'ordre du document : libellés de sections et lignes de blocs, par rang.</summary>
    public static List<string> DocumentLines(ParsedNote note) =>
    [
        .. note.Sections.Select(section => (section.Ordinal, Lines: (IEnumerable<string>)[section.Label]))
            .Concat(note.Blocks.Select(block => (block.Ordinal, Lines: block.Lines.Select(line => line.Text))))
            .OrderBy(entry => entry.Ordinal)
            .SelectMany(entry => entry.Lines),
    ];

    private static Dictionary<string, NoteOutcome> Analyze()
    {
        var notes = SteamFixtures.All.Select((name, index) => (Name: name, Note: SteamFixtures.Archived(name, index + 1))).ToList();
        var outcomes = new ArchiveAnalyzer(new NoteParser()).Analyze([.. notes.Select(entry => entry.Note)], SeedCatalog.Snapshot);
        return notes.ToDictionary(entry => entry.Name, entry => outcomes.Single(outcome => outcome.Note.Id == entry.Note.Id), StringComparer.Ordinal);
    }
}
