using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Tests.Model;

public sealed class ParsedNoteValidatorTests
{
    private static readonly ParsedPatch Live = new(
        GameVersion.Parse("10.3.1"), Channel.Live, PatchType.Bugfix, null, null, new DateOnly(2026, 12, 1), true, NoteKind.Main, Primary: true);

    private static readonly ParsedSection Perks = new(1, null, "Perks", ["Perks"], BlockRole.Change, Category.Perks, null);

    private static ParsedBlock Block(int ordinal, int? section = 1, IReadOnlyList<Nature>? natures = null) =>
        new(
            ordinal, section, BlockRole.Change, Category.Perks, null, natures ?? [Nature.Unclassified], [], null, false, false,
            [new ParsedLine(0, 0, "Sprint Burst", LineStatus.Unknown, null, false, true)],
            [new ElementLink("perk:sprint-burst", "heading")],
            []);

    private static ParsedNote Note(
        IReadOnlyList<ParsedPatch>? patches = null,
        IReadOnlyList<ParsedSection>? sections = null,
        IReadOnlyList<ParsedBlock>? blocks = null,
        IReadOnlyList<ElementStateSnapshot>? states = null,
        IReadOnlyList<DiscoveredElement>? discovered = null) =>
        new(42, 1, patches ?? [Live], sections ?? [Perks], blocks ?? [Block(1)], states ?? [], discovered ?? []);

    [Fact]
    public void A_well_formed_note_passes() => ParsedNoteValidator.Validate(Note());

    [Fact]
    public void An_unattached_note_passes() => ParsedNoteValidator.Validate(ParsedNote.Unattached(42, 1));

    [Fact]
    public void A_multi_version_note_needs_exactly_one_primary_patch()
    {
        var other = Live with { Version = GameVersion.Parse("10.3.2") };

        Assert.Throws<InvalidOperationException>(() => ParsedNoteValidator.Validate(Note(patches: [Live, other with { Primary = true }])));
        ParsedNoteValidator.Validate(Note(patches: [Live, other with { Primary = false }]));
    }

    [Fact]
    public void Blocks_without_a_patch_are_rejected() =>
        Assert.Throws<InvalidOperationException>(() => ParsedNoteValidator.Validate(Note(patches: [])));

    [Fact]
    public void Dangling_references_are_rejected()
    {
        Assert.Throws<InvalidOperationException>(() => ParsedNoteValidator.Validate(Note(blocks: [Block(1, section: 9)])));
        Assert.Throws<InvalidOperationException>(() => ParsedNoteValidator.Validate(Note(sections: [Perks with { ParentOrdinal = 7 }])));
        Assert.Throws<InvalidOperationException>(() => ParsedNoteValidator.Validate(Note(states: [new ElementStateSnapshot("perk:sprint-burst", 3, ["x"])])));
    }

    [Fact]
    public void Duplicate_ordinals_and_empty_natures_are_rejected()
    {
        Assert.Throws<InvalidOperationException>(() => ParsedNoteValidator.Validate(Note(blocks: [Block(1), Block(1)])));
        Assert.Throws<InvalidOperationException>(() => ParsedNoteValidator.Validate(Note(blocks: [Block(1, natures: [])])));
    }

    [Fact]
    public void A_discovered_element_key_must_match_its_kind() =>
        Assert.Throws<InvalidOperationException>(() => ParsedNoteValidator.Validate(
            Note(discovered: [new DiscoveredElement("perk:iridescent-head", ElementKind.Addon, "Iridescent Head", Role.Killer, null)])));
}
