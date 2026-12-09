using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Markup;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Tests.Markup;
using DbdPatchRecap.Ingestion.Tests.Support;
using DbdPatchRecap.Ingestion.Titles;

namespace DbdPatchRecap.Ingestion.Tests.Corpus;

/// <summary>Contrôles sur tout le corpus Steam (variable <c>DBD_STEAM_CORPUS</c>), limités aux notes de patch (§10).</summary>
public sealed class FullCorpusTests
{
    private static readonly Lazy<IReadOnlyList<NoteOutcome>> Outcomes = new(() => new ArchiveAnalyzer(new NoteParser()).Analyze(SteamCorpus.Archive, SeedCatalog.Snapshot));

    [CorpusFact]
    public void Every_patch_note_tree_matches_both_oracles()
    {
        var failures = SteamCorpus.Archive
            .Where(note => TitleClassifier.Classify(note.Title).Class is NoteClass.Live or NoteClass.Ptb or NoteClass.PtbToLive)
            .Where(note =>
            {
                var lines = NoteTreeBuilderTests.TextLines(NoteTreeBuilder.Build(note.Content));
                return !LosslessOracle.Lines(note.Content).SequenceEqual(lines)
                    || LosslessOracle.CharacterStream(note.Content) != LosslessOracle.CharacterStream(lines);
            })
            .Select(note => note.Title)
            .ToList();

        Assert.Empty(failures);
    }

    [CorpusFact]
    public void Every_attached_note_is_analysed_without_loss()
    {
        Assert.Empty(Outcomes.Value.Where(outcome => outcome.Error is not null).Select(outcome => $"{outcome.Note.Title}: {outcome.Error!.Message}"));

        var lossy = Outcomes.Value
            .Where(outcome => outcome.Parsed is { Patches.Count: > 0 })
            .Where(outcome => !LosslessOracle.Lines(outcome.Note.Content).SequenceEqual(FixtureArchive.DocumentLines(outcome.Parsed!)))
            .Select(outcome => outcome.Note.Title)
            .ToList();

        Assert.Empty(lossy);
    }

    [CorpusFact]
    public void Every_discovered_add_on_item_perk_or_power_has_a_role()
    {
        var roleless = Outcomes.Value
            .SelectMany(outcome => outcome.Parsed?.DiscoveredElements ?? [])
            .Where(element => element.Kind is ElementKind.Addon or ElementKind.Item or ElementKind.Perk or ElementKind.Power && element.Role is null)
            .Select(element => element.Key)
            .Distinct();

        Assert.Empty(roleless);
    }

    [CorpusFact]
    public void Each_patch_has_exactly_one_main_note_and_every_ptb_to_live_note_is_attached()
    {
        var parsed = Outcomes.Value.Select(outcome => (outcome.Note, Parsed: outcome.Parsed!)).ToList();

        var mains = parsed.SelectMany(entry => entry.Parsed.Patches).Where(patch => patch.NoteKind == NoteKind.Main)
            .GroupBy(patch => (patch.Version, patch.Channel));
        Assert.All(mains, group => Assert.Single(group));
        Assert.All(
            parsed.Where(entry => TitleClassifier.Classify(entry.Note.Title).Class == NoteClass.PtbToLive),
            entry => Assert.Equal(NoteKind.PtbToLive, Assert.Single(entry.Parsed.Patches).NoteKind));
    }
}
