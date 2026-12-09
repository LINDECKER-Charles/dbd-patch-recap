using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Tests.Support;

namespace DbdPatchRecap.Ingestion.Tests.Analysis;

/// <summary>Changements live cachés dans la zone PTB d'une note live (parseur-steam.md §5.6).</summary>
public sealed class PtbZoneLiveChangesTests
{
    private const string GhostFace = "killer:the-ghost-face";
    private const string Trickster = "killer:the-trickster";
    private const string TrickPouch = "addon:trick-pouch";
    private const string BloodyBoa = "addon:bloody-boa";

    private static readonly GameVersion Version = GameVersion.Parse("9.5.0");

    private static readonly ElementCatalog Catalog = new(new CatalogSnapshot(
    [
        Entry(GhostFace, ElementKind.Killer, "The Ghost Face", null),
        Entry(Trickster, ElementKind.Killer, "The Trickster", null),
        Entry(TrickPouch, ElementKind.Addon, "Trick Pouch", Trickster),
        Entry(BloodyBoa, ElementKind.Addon, "Bloody Boa", Trickster),
    ]));

    [Fact]
    public void A_zone_block_on_an_element_the_ptb_left_alone_becomes_a_live_change()
    {
        var live = Live(Zone(10, GhostFace));

        var block = Single(Apply(live, Ptb(Change(1, Trickster))), live);

        Assert.Equal(BlockRole.Change, block.Role);
        Assert.Equal([Nature.Unclassified], block.Natures);
        Assert.Equal([PtbZoneLiveChanges.Rule], block.NatureRules);
    }

    [Fact]
    public void A_zone_block_on_an_element_the_ptb_changed_stays_a_ptb_delta() =>
        AssertUnchanged(Live(Zone(10, Trickster)), Ptb(Change(1, Trickster)));

    [Fact]
    public void A_ptb_change_attached_to_the_owner_covers_its_sub_elements() =>
        AssertUnchanged(Live(Zone(10, Trickster, TrickPouch)), Ptb(Change(1, Trickster)));

    [Fact]
    public void A_ptb_change_to_a_sibling_add_on_covers_the_whole_kit() =>
        AssertUnchanged(Live(Zone(10, TrickPouch)), Ptb(Change(1, BloodyBoa)));

    [Fact]
    public void Content_introduced_by_the_version_has_no_earlier_live_value() =>
        AssertUnchanged(Live(Zone(10, GhostFace)), Ptb(Change(1, [], mentions: [GhostFace], rules: [NatureRules.SectionNew])));

    [Fact]
    public void A_zone_block_repeating_a_change_of_the_live_body_is_not_counted_twice() =>
        AssertUnchanged(Live(Change(1, GhostFace), Zone(10, GhostFace)), Ptb(Change(1, Trickster)));

    [Fact]
    public void Without_a_ptb_note_of_the_same_version_nothing_changes()
    {
        var live = Live(Zone(10, GhostFace));
        var otherPtb = Ptb(Change(1, Trickster)) with { Patches = [Patch(Channel.Ptb, NoteKind.Main) with { Version = GameVersion.Parse("9.6.0") }] };

        AssertUnchanged(live, otherPtb);
    }

    [Fact]
    public void Ptb_fixes_ptb_to_live_announcements_and_blocks_without_element_are_left_alone()
    {
        var fix = Zone(11, GhostFace) with { Role = BlockRole.PtbFix };
        AssertUnchanged(Live(fix, Zone(12)), Ptb(Change(1, Trickster)));

        var ptbToLive = Live(Zone(10, GhostFace)) with { Patches = [Patch(Channel.Live, NoteKind.PtbToLive)] };
        AssertUnchanged(ptbToLive, Ptb(Change(1, Trickster)));
    }

    [Fact]
    public void The_result_does_not_depend_on_the_order_of_the_notes()
    {
        var live = Live(Zone(10, GhostFace), Zone(11, Trickster));
        var ptb = Ptb(Change(1, Trickster));

        var forward = Apply(live, ptb).Single(outcome => outcome.Note.Id == live.SourceNoteId).Parsed!;
        var backward = PtbZoneLiveChanges.Apply([Outcome(ptb), Outcome(live)], Catalog).Single(outcome => outcome.Note.Id == live.SourceNoteId).Parsed!;

        Assert.Equal(Summary(forward), Summary(backward));
        Assert.Equal([(BlockRole.Change, PtbZoneLiveChanges.Rule), (BlockRole.PtbDelta, "not_a_change")], Summary(forward));

        static List<(BlockRole, string)> Summary(ParsedNote note) => [.. note.Blocks.Select(block => (block.Role, string.Join(',', block.NatureRules)))];
    }

    [Fact]
    public void Live_changes_of_the_9_5_0_ptb_zone_reach_the_recap_and_ptb_deltas_stay_folded()
    {
        var note = FixtureArchive.Parsed("9.5.0-live");

        var flipped = note.Blocks.Where(block => block.NatureRules.Contains(PtbZoneLiveChanges.Rule, StringComparer.Ordinal)).ToList();

        Assert.Equal([GhostFace, GhostFace, "killer:the-wraith", "perk:low-profile"], flipped.Select(block => block.ElementPath[^1].ElementKey));
        Assert.All(flipped, block => Assert.Equal(BlockRole.Change, block.Role));
        Assert.Contains(flipped, block => block.Lines[0].Text.StartsWith("Survivors can now reveal Ghost Face", StringComparison.Ordinal));
        Assert.Contains(note.Blocks, block => block.Role == BlockRole.PtbDelta && block.ElementPath.Any(link => link.ElementKey == Trickster));
    }

    private static void AssertUnchanged(ParsedNote live, ParsedNote ptb) =>
        Assert.Same(live, Apply(live, ptb).Single(outcome => outcome.Note.Id == live.SourceNoteId).Parsed);

    private static ParsedBlock Single(IReadOnlyList<NoteOutcome> outcomes, ParsedNote live) =>
        Assert.Single(outcomes.Single(outcome => outcome.Note.Id == live.SourceNoteId).Parsed!.Blocks);

    private static IReadOnlyList<NoteOutcome> Apply(ParsedNote live, ParsedNote ptb) =>
        PtbZoneLiveChanges.Apply([Outcome(live), Outcome(ptb)], Catalog);

    private static NoteOutcome Outcome(ParsedNote parsed)
    {
        var at = new DateTimeOffset(2026, 3, 17, 15, 0, 0, TimeSpan.Zero);
        var note = new ArchivedNote(parsed.SourceNoteId, SourceKind.Steam, $"{parsed.SourceNoteId}", "note", null, at, at, "x", "sha", []);
        return new NoteOutcome(note, parsed, null);
    }

    private static ParsedNote Live(params ParsedBlock[] blocks) => Note(1, Patch(Channel.Live, NoteKind.Main), blocks);

    private static ParsedNote Ptb(params ParsedBlock[] blocks) => Note(2, Patch(Channel.Ptb, NoteKind.Main), blocks);

    private static ParsedNote Note(long id, ParsedPatch patch, ParsedBlock[] blocks) => new(id, 4, [patch], [], blocks, [], []);

    private static ParsedPatch Patch(Channel channel, NoteKind kind) =>
        new(Version, channel, channel == Channel.Ptb ? PatchType.Ptb : PatchType.Chapter, null, null, new DateOnly(2026, 3, 17), true, kind, Primary: true);

    private static ParsedBlock Zone(int ordinal, params string[] path) =>
        Block(ordinal, BlockRole.PtbDelta, path, [], ["not_a_change"]);

    private static ParsedBlock Change(int ordinal, params string[] path) => Block(ordinal, BlockRole.Change, path, [], [NatureRules.Default]);

    private static ParsedBlock Change(int ordinal, string[] path, string[] mentions, string[] rules) => Block(ordinal, BlockRole.Change, path, mentions, rules);

    private static ParsedBlock Block(int ordinal, BlockRole role, string[] path, string[] mentions, string[] rules) =>
        new(
            ordinal, null, role, Category.Killers, null, [Nature.Unclassified], rules, null, false, false,
            [new ParsedLine(0, 0, "Line", LineStatus.Unknown, null, false, false)],
            [.. path.Select(key => new ElementLink(key, "heading"))],
            [.. mentions.Select(key => new ElementLink(key, "mention"))]);

    private static CatalogEntry Entry(string key, ElementKind kind, string name, string? owner) =>
        new(key, kind, name, Role.Killer, owner, ElementOrigin.Catalog, []);
}
