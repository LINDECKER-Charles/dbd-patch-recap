using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Tests.Support;

namespace DbdPatchRecap.Ingestion.Tests.Analysis;

public sealed class NoteParserTests
{
    public static TheoryData<string> Fixtures => [.. SteamFixtures.All];

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Sections_and_blocks_restore_the_whole_note_in_order(string fixture)
    {
        var content = SteamFixtures.Raw(fixture).Content;

        var lines = FixtureArchive.DocumentLines(FixtureArchive.Parsed(fixture));

        Assert.Equal(LosslessOracle.Lines(content), lines);
        Assert.Equal(LosslessOracle.CharacterStream(content), LosslessOracle.CharacterStream(lines));
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Parsed_note_is_valid_and_never_decides_buff_or_nerf(string fixture)
    {
        var note = FixtureArchive.Parsed(fixture);

        ParsedNoteValidator.Validate(note);
        Assert.All(note.Blocks, block => Assert.DoesNotContain(block.Natures, nature => nature is Nature.Buff or Nature.Nerf));
        Assert.All(note.Blocks, block => Assert.Equal(block.Natures.Count, block.Natures.Distinct().Count()));
    }

    [Fact]
    public void Bugfix_patch_does_not_add_an_element_introduced_by_the_chapter()
    {
        var note = FixtureArchive.Parsed("10.3.1-live");

        Assert.DoesNotContain(note.Blocks, block => block.Natures.Contains(Nature.Addition) && block.ElementPath.Count > 0);
        var gift = Assert.Single(note.Blocks, block => block.ElementPath.Any(link => link.ElementKey == "perk:best-gift-ever"));
        Assert.Contains(NatureRules.SectionNewRepeat, gift.NatureRules);
    }

    [Fact]
    public void Chapter_adds_its_new_elements()
    {
        var note = FixtureArchive.Parsed("10.3.0-live");

        var gift = note.Blocks.First(block => block.ElementPath.Any(link => link.ElementKey == "perk:best-gift-ever"));
        Assert.Contains(Nature.Addition, gift.Natures);
        Assert.Contains(NatureRules.SectionNew, gift.NatureRules);
    }

    [Fact]
    public void Changes_from_ptb_are_ptb_deltas_of_the_live_note()
    {
        var note = FixtureArchive.Parsed("10.3.0-live");

        var section = Assert.Single(note.Sections, section => section is { Label: "Changes from PTB", ParentOrdinal: null });
        var nested = note.Sections.Where(child => child.Path[0] == section.Label).Select(child => child.Ordinal).ToHashSet();
        var blocks = note.Blocks.Where(block => block.SectionOrdinal is { } ordinal && nested.Contains(ordinal)).ToList();
        Assert.NotEmpty(blocks);
        Assert.All(blocks, block => Assert.Equal(BlockRole.PtbDelta, block.Role));
        Assert.All(note.Sections.Where(child => nested.Contains(child.Ordinal)), child => Assert.Equal(BlockRole.PtbDelta, child.Role));
    }

    [Fact]
    public void Calm_spirit_keeps_its_context_line_then_its_delta_with_the_previous_value()
    {
        var block = Assert.Single(FixtureArchive.Parsed("10.3.0-live").Blocks, block => block.ElementPath.Any(link => link.ElementKey == "perk:calm-spirit"));

        var lines = block.Lines.Where(line => !line.Heading && !line.DevNote).ToList();
        Assert.Equal([LineStatus.Context, LineStatus.Delta], lines.Select(line => line.Status));
        Assert.Equal([null, "8/9/10%"], lines.Select(line => line.PreviousValue));
        Assert.True(block.Lines[0].Heading);
    }

    [Fact]
    public void End_transmission_lists_twenty_ptb_delta_lines()
    {
        var lines = FixtureArchive.Parsed("7.0.0-live").Blocks
            .Where(block => block.Role == BlockRole.PtbDelta)
            .SelectMany(block => block.Lines)
            .Count(line => !line.Heading);

        Assert.Equal(20, lines);
    }

    [Theory]
    [InlineData("10.3.0-live", "Changes from PTB", "killer:the-terrifier")]
    [InlineData("7.0.0-live", "Public Test Build (PTB) Adjustments", "killer:the-singularity")]
    public void Killer_section_attaches_its_blocks_to_the_killer(string fixture, string root, string killer)
    {
        var note = FixtureArchive.Parsed(fixture);

        Assert.Contains(note.Blocks, block => block.ElementPath.Count > 0 && block.ElementPath[0].ElementKey == killer
            && note.Sections.Single(section => section.Ordinal == block.SectionOrdinal).Path[0] == root);
    }

    [Fact]
    public void Bug_fixes_take_the_fix_nature_and_their_topic()
    {
        var note = FixtureArchive.Parsed("10.3.1-live");

        var fixes = note.Blocks.Where(block => block.Role == BlockRole.Bugfix).ToList();
        Assert.NotEmpty(fixes);
        Assert.All(fixes, block => Assert.Equal([Nature.Fix], block.Natures));
        Assert.Contains(fixes, block => block.Topic is not null && block.Category == block.Topic);
    }

    [Fact]
    public void Mentions_name_elements_cited_in_the_text_without_repeating_the_path()
    {
        var note = FixtureArchive.Parsed("7.0.0-live");

        Assert.Contains(note.Blocks, block => block.Mentions.Any(link => link.ElementKey == "killer:the-singularity"));
        Assert.All(note.Blocks, block => Assert.Empty(block.Mentions.Select(link => link.ElementKey).Intersect(block.ElementPath.Select(link => link.ElementKey))));
    }

    [Fact]
    public void Restated_perk_description_becomes_a_full_state_without_annotations()
    {
        var note = FixtureArchive.Parsed("10.3.0-live");

        var state = Assert.Single(note.ElementStates, state => state.ElementKey == "perk:calm-spirit");
        Assert.Equal(
            ["You do not scare Crows or scream.", "You bless and cleanse Totems, and unlock Chests silently, and 23/24/25% faster."],
            state.Lines);
        Assert.True(note.Blocks.Single(block => block.Ordinal == state.BlockOrdinal).FullText);
    }

    [Fact]
    public void Discovered_elements_are_carried_by_every_note_that_references_them()
    {
        foreach (var fixture in SteamFixtures.All)
        {
            var note = FixtureArchive.Parsed(fixture);
            var discovered = note.DiscoveredElements.Select(element => element.Key).ToHashSet();
            var referenced = note.Blocks.SelectMany(block => block.ElementPath.Concat(block.Mentions)).Select(link => link.ElementKey);
            var known = SeedCatalog.Snapshot.Elements.Select(element => element.Key).ToHashSet();
            Assert.All(referenced, key => Assert.True(known.Contains(key) || discovered.Contains(key), $"{fixture} : {key}"));
        }
    }

    [Fact]
    public void Analysis_does_not_depend_on_archive_order()
    {
        var notes = SteamFixtures.All.Select((name, index) => SteamFixtures.Archived(name, index + 1)).ToList();
        var parser = new NoteParser();

        var forward = new ArchiveAnalyzer(parser).Analyze(notes, SeedCatalog.Snapshot).Select(Describe);
        var backward = new ArchiveAnalyzer(parser).Analyze([.. Enumerable.Reverse(notes)], SeedCatalog.Snapshot).Select(Describe);

        Assert.Equal(forward, backward);
    }

    [Fact]
    public void Rename_signal_produces_an_alias_on_the_current_element()
    {
        var note = NoteSnippet.Parse("[h1]Perks[/h1][list][*]Second Wind - Steve Harrington Perk (was Renewal)[list][*]Heals you.[/list][/list]");

        Assert.Contains(new ElementAliasSignal("perk:second-wind", "Renewal"), note.Aliases);
    }

    private static string Describe(NoteOutcome outcome) =>
        outcome.Parsed is not { } note
            ? $"{outcome.Note.Id}:error"
            : $"{note.SourceNoteId}:{string.Join(',', note.Patches)}:{note.Blocks.Count}:"
                + string.Join('|', note.Blocks.Select(block => $"{string.Join(',', block.Natures)}/{string.Join(',', block.ElementPath.Select(link => link.ElementKey))}/{string.Join(',', block.Mentions.Select(link => link.ElementKey))}"))
                + $":{string.Join(',', note.DiscoveredElements.Select(element => element.Key))}"
                + $":{string.Join('|', note.ElementStates.Select(state => $"{state.ElementKey}/{state.BlockOrdinal}/{string.Join('/', state.Lines)}"))}";
}
