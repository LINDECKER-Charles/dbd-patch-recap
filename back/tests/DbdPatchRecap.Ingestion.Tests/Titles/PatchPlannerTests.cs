using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Tests.Support;
using DbdPatchRecap.Ingestion.Titles;

namespace DbdPatchRecap.Ingestion.Tests.Titles;

public sealed class PatchPlannerTests
{
    [Fact]
    public void Ptb_to_live_note_joins_the_live_chapter_published_after_it()
    {
        var note = FixtureArchive.Parsed("10.3.0-ptb_to_live");

        var patch = Assert.Single(note.Patches);
        Assert.Equal(("10.3.0", Channel.Live, NoteKind.PtbToLive), (patch.Version.ToString(), patch.Channel, patch.NoteKind));
        Assert.All(note.Blocks, block => Assert.Equal(BlockRole.PtbDelta, block.Role));
    }

    [Fact]
    public void Patch_metadata_comes_from_the_main_note_and_is_shared_by_every_note()
    {
        var main = Assert.Single(FixtureArchive.Parsed("10.3.0-live").Patches);
        var ptbToLive = Assert.Single(FixtureArchive.Parsed("10.3.0-ptb_to_live").Patches);

        Assert.Equal(NoteKind.Main, main.NoteKind);
        Assert.Equal((PatchType.Chapter, "Terrifier", "47"), (main.Type, main.Name, main.ChapterNumber));
        Assert.Equal(main with { NoteKind = NoteKind.PtbToLive }, ptbToLive);
        Assert.Equal(DateOnly.FromDateTime(SteamFixtures.Raw("10.3.0-live").PublishedAt.UtcDateTime), main.ReleasedOn);
    }

    [Theory]
    [InlineData("10.2.0-live", PatchType.MidChapter)]
    [InlineData("10.2.2a-live", PatchType.Backend)]
    [InlineData("10.0.1-live", PatchType.Bugfix)]
    [InlineData("7.0.0-live", PatchType.Chapter)]
    [InlineData("10.3.0-ptb", PatchType.Ptb)]
    public void Patch_type_follows_the_title(string fixture, PatchType type) =>
        Assert.Equal(type, Assert.Single(FixtureArchive.Parsed(fixture).Patches).Type);

    [Theory]
    [InlineData("1.0.2-live", true)]
    [InlineData("5.1.0-live", true)]
    [InlineData("10.3.1-live", true)]
    public void Fixture_notes_are_complete(string fixture, bool complete) =>
        Assert.Equal(complete, Assert.Single(FixtureArchive.Parsed(fixture).Patches).Complete);

    [Theory]
    [InlineData("5.9.9", 2, false)]
    [InlineData("5.9.9", 3, true)]
    [InlineData("6.0.1", 1, true)]
    public void Completeness_floor_tolerates_short_notes_only_from_6_0_1(string version, int changeLines, bool complete) =>
        Assert.Equal(complete, Completeness.IsComplete(GameVersion.Parse(version), "Fixed a crash.", changeLines));

    [Fact]
    public void A_pointer_to_the_full_notes_is_never_complete() =>
        Assert.False(Completeness.IsComplete(GameVersion.Parse("8.0.0"), "Read the full patch notes here.", 4));

    [Fact]
    public void Several_notes_citing_a_version_keep_one_main_and_mark_the_others_hotfix()
    {
        var first = Note(1, "7.4.1 | Bugfix Patch", new DateTimeOffset(2023, 12, 5, 15, 0, 0, TimeSpan.Zero));
        var second = Note(2, "7.4.1 Bugfix Patch - Fixes for Xbox", new DateTimeOffset(2023, 12, 7, 15, 0, 0, TimeSpan.Zero));

        var plan = PatchPlanner.Plan([Planned(second), Planned(first)], SeedCatalog.Create());

        Assert.Equal(NoteKind.Main, Assert.Single(plan[1]).NoteKind);
        Assert.Equal(NoteKind.Hotfix, Assert.Single(plan[2]).NoteKind);
        Assert.Equal(new DateOnly(2023, 12, 5), plan[2][0].ReleasedOn);
    }

    [Fact]
    public void A_version_only_cited_second_merges_into_the_primary_version()
    {
        var note = Note(1, "6.1.2/6.1.3 | BUGFIX PATCH", new DateTimeOffset(2022, 8, 2, 15, 0, 0, TimeSpan.Zero));

        var patch = Assert.Single(PatchPlanner.Plan([Planned(note)], SeedCatalog.Create())[1]);

        Assert.Equal(("6.1.3", true, true, NoteKind.Main), (patch.Version.ToString(), patch.Primary, patch.Complete, patch.NoteKind));
    }

    [Fact]
    public void A_secondary_version_with_its_own_note_keeps_its_patch()
    {
        var own = Note(1, "Update 1.2.0", new DateTimeOffset(2016, 10, 18, 15, 0, 0, TimeSpan.Zero));
        var both = Note(2, "Updates 1.2.0 & 1.2.1", new DateTimeOffset(2016, 10, 25, 15, 0, 0, TimeSpan.Zero));

        var plan = PatchPlanner.Plan([Planned(own), Planned(both)], SeedCatalog.Create());

        Assert.Equal(("1.2.0", NoteKind.Main), (Assert.Single(plan[1]).Version.ToString(), plan[1][0].NoteKind));
        Assert.Equal(
            [("1.2.1", NoteKind.Main, true), ("1.2.0", NoteKind.Hotfix, false)],
            plan[2].Select(patch => (patch.Version.ToString(), patch.NoteKind, patch.Primary)));
    }

    [Fact]
    public void A_ptb_to_live_note_without_a_later_live_chapter_stays_unattached()
    {
        var note = Note(1, "PTB-to-Live Update | Unknown Chapter", new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));

        Assert.Empty(PatchPlanner.Plan([Planned(note)], SeedCatalog.Create()));
    }

    private static PlannedNote Planned(ArchivedNote note) => new(note, TitleClassifier.Classify(note.Title), 10, false);

    private static ArchivedNote Note(long id, string title, DateTimeOffset publishedAt) =>
        new(id, SourceKind.Steam, id.ToString(System.Globalization.CultureInfo.InvariantCulture), title, null, publishedAt, publishedAt, "[list][*]Fixed a crash.[/list]", "sha", []);
}
