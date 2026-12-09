using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Tests.Support;

namespace DbdPatchRecap.Ingestion.Tests.Analysis;

/// <summary>
/// Zone PTB d'une note live (ADR 0005, parseur-steam.md §5.5) : rien de ce qui suit le marqueur n'atteint le récap, sauf les
/// changements live que la PTB de même version n'avait pas (§5.6).
/// </summary>
public sealed class PtbZoneTests
{
    [Theory]
    [InlineData("10.0.0-live")]
    [InlineData("9.6.0-live")]
    [InlineData("9.5.0-live")]
    public void Nothing_after_the_ptb_marker_reaches_the_recap(string fixture)
    {
        var note = FixtureArchive.Parsed(fixture);
        var marker = note.Sections.First(section => section.Role is BlockRole.PtbDelta or BlockRole.PtbFix).Ordinal;

        // Les changements live que la PTB de même version n'avait pas forment la seule exception (§5.6).
        var after = note.Blocks
            .Where(block => block.Ordinal > marker && block.Role != BlockRole.KnownIssue && !block.NatureRules.Contains(PtbZoneLiveChanges.Rule))
            .ToList();

        Assert.NotEmpty(after);
        Assert.All(after, block => Assert.True(block.Role is BlockRole.PtbDelta or BlockRole.PtbFix, $"{fixture} bloc {block.Ordinal} : {block.Role}"));
    }

    [Fact]
    public void Empty_changes_from_ptb_heading_hands_its_role_to_the_slasher_section()
    {
        var note = FixtureArchive.Parsed("10.0.0-live");

        var coffee = Assert.Single(note.Blocks, block => block.Lines.Any(line => line.Text.StartsWith("Haste decreased to 8%", StringComparison.Ordinal)));

        Assert.Equal(BlockRole.PtbDelta, coffee.Role);
        Assert.DoesNotContain(note.Blocks, block => block.Ordinal > coffee.Ordinal && block.Role is BlockRole.Change or BlockRole.Bugfix);
        Assert.Equal(99, note.Blocks.Count(block => block.Role == BlockRole.Bugfix));
    }

    [Fact]
    public void Second_bug_fixes_after_the_ptb_marker_are_ptb_fixes()
    {
        var note = FixtureArchive.Parsed("9.6.0-live");

        var bugFixes = note.Sections.Where(section => section is { Label: "Bug Fixes", ParentOrdinal: null }).ToList();

        Assert.Equal([BlockRole.Bugfix, BlockRole.PtbFix], bugFixes.Select(section => section.Role));
        Assert.Equal(14, note.Blocks.Count(block => block.SectionOrdinal == bugFixes[1].Ordinal && block.Role == BlockRole.PtbFix));
    }

    [Theory]
    [InlineData("6.7.0-live", "Bug Fixes")]
    [InlineData("5.1.0-live", "Technical Updates")]
    public void Sections_after_a_ptb_section_with_content_stay_live_without_an_earlier_bug_fixes(string fixture, string label)
    {
        var note = FixtureArchive.Parsed(fixture);

        var section = Assert.Single(note.Sections, section => section.Label == label && section.ParentOrdinal is null);

        Assert.Contains(note.Sections, other => other.Role == BlockRole.PtbDelta && other.Ordinal < section.Ordinal);
        Assert.True(section.Role is BlockRole.Change or BlockRole.Bugfix, $"{label} : {section.Role}");
        var nested = note.Sections.Where(child => child.Ordinal == section.Ordinal || child.ParentOrdinal == section.Ordinal).Select(child => child.Ordinal).ToHashSet();
        Assert.Contains(note.Blocks, block => block.SectionOrdinal is { } ordinal && nested.Contains(ordinal) && block.Role == section.Role);
    }

    [Fact]
    public void Empty_ptb_heading_opens_the_zone_until_known_issues()
    {
        var note = NoteSnippet.Parse(
            "[h2]Changes from PTB[/h2][h2]New Killer: The Slasher[/h2][list][*]Pinned rescues are no longer considered healing actions[/list]"
            + "[h2]Known Issues[/h2][list][*]The Slasher may clip through lockers.[/list][h2]Release Schedule[/h2][list][*]Today.[/list]");

        Assert.Equal([BlockRole.PtbDelta, BlockRole.KnownIssue, BlockRole.Meta], note.Blocks.Select(block => block.Role));
    }

    [Theory]
    [InlineData("PTB BUG FIXES")]
    [InlineData("PTB Bugfixes")]
    [InlineData("Bug Fixes from PTB")]
    public void Ptb_bug_fix_labels_are_ptb_fixes(string label) =>
        Assert.Equal(BlockRole.PtbFix, SectionRules.Match(label)?.Role);
}
