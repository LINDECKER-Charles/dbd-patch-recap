using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Titles;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <summary>Note archivée et son analyse, ou l'erreur qui l'a empêchée.</summary>
public sealed record NoteOutcome(ArchivedNote Note, ParsedNote? Parsed, Exception? Error);

/// <summary>
/// Analyse de toute l'archive, indépendante de l'ordre d'arrivée des notes : une première passe découvre les éléments
/// et mesure chaque note, la planification rattache les notes aux patchs, une seconde passe produit le résultat final
/// avec le référentiel complet, dans l'ordre de publication (règle « ajout au premier patch live », dernier état live connu).
/// Une dernière passe confronte les zones PTB des notes live aux notes PTB de même version (<see cref="PtbZoneLiveChanges"/>).
/// </summary>
public sealed class ArchiveAnalyzer(INoteParser parser)
{
    private static readonly NoteClass[] PatchClasses = [NoteClass.Live, NoteClass.Ptb, NoteClass.PtbToLive];

    public IReadOnlyList<NoteOutcome> Analyze(IReadOnlyList<ArchivedNote> archive, CatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(snapshot);

        var notes = archive
            .OrderBy(note => note.PublishedAt)
            .ThenBy(note => note.Id)
            .Select(note => (Note: note, Title: TitleClassifier.Classify(note.Title)))
            .ToList();

        var discovery = new ElementCatalog(snapshot);
        var planned = new List<PlannedNote>();
        var renames = new List<ElementAliasSignal>();
        var pendingRenames = new List<RenameSignal>();
        foreach (var (note, title) in notes.Where(entry => PatchClasses.Contains(entry.Title.Class)))
        {
            var analysis = NoteAnalyzer.Analyze(note.Content, discovery, title.Class == NoteClass.PtbToLive ? BlockRole.PtbDelta : null);
            planned.Add(new PlannedNote(note, title, analysis.ChangeLineCount, analysis.AnnouncesNewCharacter));
            renames.AddRange(analysis.Blocks.SelectMany(block => block.Renames));
            pendingRenames.AddRange(analysis.Blocks.SelectMany(block => block.PendingRenames));
        }

        // Un nouveau nom découvert après l'annonce du renommage (perk générique cité plus tard) reçoit son ancien nom.
        renames.AddRange(pendingRenames.Select(rename => NoteAnalyzer.ResolveRename(discovery, rename)).OfType<ElementAliasSignal>());

        var plan = PatchPlanner.Plan(planned, discovery);
        var catalog = discovery.Snapshot(renames);
        var introduced = new HashSet<string>(StringComparer.Ordinal);
        var liveStateLengths = new Dictionary<string, int>(StringComparer.Ordinal);
        var outcomes = new List<NoteOutcome>(notes.Count);
        foreach (var (note, title) in notes)
        {
            var patches = plan.GetValueOrDefault(note.Id) ?? [];
            try
            {
                var parsed = parser.Parse(note, new ParseContext(catalog, title.Class, patches, introduced) { LiveStateLengths = liveStateLengths });
                ParsedNoteValidator.Validate(parsed);
                introduced.UnionWith(NoteParser.IntroducedBy(parsed));
                RecordLiveStates(parsed, liveStateLengths);
                outcomes.Add(new NoteOutcome(note, parsed, null));
            }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or FormatException)
            {
                outcomes.Add(new NoteOutcome(note, null, exception));
            }
        }

        return PtbZoneLiveChanges.Apply(outcomes, catalog);
    }

    private static void RecordLiveStates(ParsedNote parsed, Dictionary<string, int> lengths)
    {
        if (!parsed.Patches.Any(patch => patch.Primary && patch.Channel == Channel.Live))
        {
            return;
        }

        foreach (var state in parsed.ElementStates)
        {
            lengths[state.ElementKey] = state.Lines.Count;
        }
    }
}
