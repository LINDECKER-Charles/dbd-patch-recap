using DbdPatchRecap.Api.Tests.Fixtures;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Infrastructure.Catalog;
using DbdPatchRecap.Infrastructure.Ingestion;
using DbdPatchRecap.Infrastructure.Persistence;
using DbdPatchRecap.Ingestion.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace DbdPatchRecap.Api.Tests.Integration;

public sealed class IngestionStoreTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTimeOffset PublishedAt = new(2026, 12, 1, 18, 3, 30, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));

    private static RawNote Raw(string content = "[h2]Perks[/h2][list][*]Sprint Burst[/list]") =>
        new(SourceKind.Steam, "5123456789", "10.3.1 | Bugfix Patch", "https://store.steampowered.com/news/app/381210/view/5123456789", PublishedAt, content, ["patchnotes"]);

    private async Task<T> WithStoreAsync<T>(Func<EfIngestionStore, Task<T>> action)
    {
        await using var database = CreateDbContext();
        return await action(new EfIngestionStore(database, _time));
    }

    private async Task WithStoreAsync(Func<EfIngestionStore, Task> action)
    {
        await using var database = CreateDbContext();
        await action(new EfIngestionStore(database, _time));
    }

    private async Task SeedCatalogAsync()
    {
        await using var database = CreateDbContext();
        await new CatalogSeeder(database).SeedAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Archiving_deduplicates_by_content_and_keeps_every_revision()
    {
        var first = await WithStoreAsync(store => store.ArchiveAsync(Raw(), CancellationToken.None));
        var again = await WithStoreAsync(store => store.ArchiveAsync(Raw(), CancellationToken.None));
        var revised = await WithStoreAsync(store => store.ArchiveAsync(Raw("edited on Steam"), CancellationToken.None));
        var reverted = await WithStoreAsync(store => store.ArchiveAsync(Raw(), CancellationToken.None));

        Assert.Equal(ArchiveStatus.Created, first.Status);
        Assert.Equal((first.SourceNoteId, ArchiveStatus.Unchanged), (again.SourceNoteId, again.Status));
        Assert.Equal(ArchiveStatus.Revised, revised.Status);
        Assert.Equal((first.SourceNoteId, ArchiveStatus.Revised), (reverted.SourceNoteId, reverted.Status));

        await using var database = CreateDbContext();
        var notes = await database.SourceNotes.OrderBy(note => note.Id).ToListAsync();
        Assert.Equal(2, notes.Count);
        Assert.Null(notes[0].SupersededById);
        Assert.Equal(notes[0].Id, notes[1].SupersededById);
        Assert.Equal(64, notes[0].ContentSha256.Length);
        Assert.Equal(["patchnotes"], notes[0].Tags);

        var current = await WithStoreAsync(async store => await store.StreamCurrentNotesAsync(CancellationToken.None).ToListAsync());
        Assert.Equal(first.SourceNoteId, Assert.Single(current).Id);
    }

    [Fact]
    public async Task Duplicate_source_items_are_recorded_once()
    {
        var note = await WithStoreAsync(store => store.ArchiveAsync(Raw(), CancellationToken.None));

        await WithStoreAsync(store => store.RecordAliasAsync(note.SourceNoteId, "999", CancellationToken.None));
        await WithStoreAsync(store => store.RecordAliasAsync(note.SourceNoteId, "999", CancellationToken.None));

        await using var database = CreateDbContext();
        Assert.Equal(1, await database.SourceNoteAliases.CountAsync());
    }

    [Fact]
    public async Task Replacing_derived_data_twice_leaves_a_single_copy()
    {
        await SeedCatalogAsync();
        var note = await WithStoreAsync(store => store.ArchiveAsync(Raw(), CancellationToken.None));

        await WithStoreAsync(store => store.ReplaceDerivedAsync(SampleNotes.Bugfix(note.SourceNoteId), CancellationToken.None));
        await WithStoreAsync(store => store.ReplaceDerivedAsync(SampleNotes.Bugfix(note.SourceNoteId), CancellationToken.None));

        await using var database = CreateDbContext();
        var patch = await database.Patches.Include(stored => stored.Notes).SingleAsync();
        Assert.Equal(("10.3.1", "10.3.1", 1), (patch.Slug, patch.Version, patch.ParserVersion));
        Assert.Equal(GameVersion.Parse("10.3.1").SortKey, patch.VersionSort);
        Assert.Equal(new DateOnly(2026, 12, 1), patch.ReleasedOn);
        Assert.Equal(NoteKind.Main, Assert.Single(patch.Notes).Kind);
        Assert.Equal(2, await database.Sections.CountAsync());
        Assert.Equal(2, await database.ChangeBlocks.CountAsync());
        Assert.Equal(3, await database.ChangeLines.CountAsync());
        Assert.Equal(4, await database.BlockElements.CountAsync());
        Assert.Equal(1, await database.ElementStates.CountAsync());

        var block = await database.ChangeBlocks
            .Include(stored => stored.Lines)
            .Include(stored => stored.Elements).ThenInclude(link => link.Element)
            .Include(stored => stored.Section)
            .SingleAsync(stored => stored.Ordinal == 1);
        Assert.Equal([Nature.Unclassified], block.Natures);
        Assert.Equal(["section_update"], block.NatureRules);
        Assert.Equal(Nature.Buff, block.NatureSuggestion);
        Assert.Equal(["Perks", "Survivor Perks"], block.Section!.Path);
        Assert.Equal(["survivor:meg-thomas", "perk:sprint-burst"], block.Elements.OrderBy(link => link.Position).Select(link => link.Element!.Key));
        Assert.Equal("150 %", block.Lines.Single(line => line.Status == LineStatus.Delta).PreviousValue);

        var state = await database.ElementStates.SingleAsync();
        Assert.Equal(["Sprint Burst", "Run at 150 % speed (was 150 %)."], state.Lines);
    }

    [Fact]
    public async Task Blocks_are_searchable_in_english_full_text()
    {
        await SeedCatalogAsync();
        var note = await WithStoreAsync(store => store.ArchiveAsync(Raw(), CancellationToken.None));
        await WithStoreAsync(store => store.ReplaceDerivedAsync(SampleNotes.Bugfix(note.SourceNoteId), CancellationToken.None));

        await using var database = CreateDbContext();
        var matches = await database.Database
            .SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM change_blocks WHERE search_vector @@ plainto_tsquery('english', 'running speeds')")
            .SingleAsync();
        Assert.Equal(1, matches);
    }

    [Fact]
    public async Task Discovered_elements_are_created_once_with_their_owner()
    {
        await SeedCatalogAsync();
        var note = await WithStoreAsync(store => store.ArchiveAsync(Raw(), CancellationToken.None));

        await WithStoreAsync(store => store.ReplaceDerivedAsync(SampleNotes.Bugfix(note.SourceNoteId), CancellationToken.None));
        await WithStoreAsync(store => store.ReplaceDerivedAsync(SampleNotes.Bugfix(note.SourceNoteId), CancellationToken.None));

        await using var database = CreateDbContext();
        var addon = await database.Elements.Include(element => element.Owner).SingleAsync(element => element.Key == SampleNotes.DiscoveredAddon);
        Assert.Equal(ElementOrigin.Discovered, addon.Origin);
        Assert.Equal("killer:the-nurse", addon.Owner!.Key);
        Assert.Equal("bad man s last breath", addon.NormalizedName);

        Assert.Equal(1, await database.Elements.CountAsync(element => element.Origin == ElementOrigin.Discovered));

        // L'analyse ne part que du référentiel : une découverte est redonnée par les notes à chaque rejeu, jamais relue.
        var catalog = await WithStoreAsync(store => store.LoadCatalogAsync(CancellationToken.None));
        Assert.Equal(CatalogSeederTests.SeedElements, catalog.Elements.Count);
        Assert.All(catalog.Elements, entry => Assert.Equal(ElementOrigin.Catalog, entry.Origin));
        Assert.DoesNotContain(catalog.Elements, entry => entry.Key == SampleNotes.DiscoveredAddon);
    }

    [Fact]
    public async Task An_invalid_note_rolls_back_and_keeps_the_previous_data()
    {
        await SeedCatalogAsync();
        var note = await WithStoreAsync(store => store.ArchiveAsync(Raw(), CancellationToken.None));
        await WithStoreAsync(store => store.ReplaceDerivedAsync(SampleNotes.Bugfix(note.SourceNoteId), CancellationToken.None));

        var valid = SampleNotes.Bugfix(note.SourceNoteId);
        var broken = valid with { Blocks = [valid.Blocks[0], SampleNotes.MentionOnly("perk:does-not-exist")] };
        await Assert.ThrowsAsync<InvalidOperationException>(() => WithStoreAsync(store => store.ReplaceDerivedAsync(broken, CancellationToken.None)));

        await using var database = CreateDbContext();
        Assert.Equal(2, await database.ChangeBlocks.CountAsync());
        Assert.Single(await database.Patches.ToListAsync());
    }

    [Fact]
    public async Task A_failed_replace_leaves_nothing_tracked_for_the_next_note()
    {
        await SeedCatalogAsync();
        var first = await WithStoreAsync(store => store.ArchiveAsync(Raw(), CancellationToken.None));
        var second = await WithStoreAsync(store => store.ArchiveAsync(Raw() with { ExternalId = "5123456790" }, CancellationToken.None));
        var valid = SampleNotes.Bugfix(first.SourceNoteId);
        var broken = valid with { Blocks = [valid.Blocks[0], SampleNotes.MentionOnly("perk:does-not-exist")] };

        await using (var database = CreateDbContext())
        {
            var store = new EfIngestionStore(database, _time);
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReplaceDerivedAsync(broken, CancellationToken.None));
            await store.ReplaceDerivedAsync(SampleNotes.Bugfix(second.SourceNoteId), CancellationToken.None);
        }

        await using var check = CreateDbContext();
        Assert.Equal([second.SourceNoteId], await check.PatchNotes.Select(link => link.SourceNoteId).ToListAsync());
        Assert.Equal(2, await check.ChangeBlocks.CountAsync(block => block.SourceNoteId == second.SourceNoteId));
        Assert.Equal(0, await check.ChangeBlocks.CountAsync(block => block.SourceNoteId == first.SourceNoteId));
        Assert.Equal(1, await check.Elements.CountAsync(element => element.Key == SampleNotes.DiscoveredAddon));
    }

    [Fact]
    public async Task A_note_that_loses_its_patch_removes_the_orphan_patch()
    {
        await SeedCatalogAsync();
        var note = await WithStoreAsync(store => store.ArchiveAsync(Raw(), CancellationToken.None));
        await WithStoreAsync(store => store.ReplaceDerivedAsync(SampleNotes.Bugfix(note.SourceNoteId), CancellationToken.None));

        await WithStoreAsync(store => store.ReplaceDerivedAsync(ParsedNote.Unattached(note.SourceNoteId, 2), CancellationToken.None));

        await using var database = CreateDbContext();
        Assert.Empty(await database.Patches.ToListAsync());
        Assert.Empty(await database.ChangeBlocks.ToListAsync());
        // Une note seule ne purge pas les découvertes : seul le rejeu complet le fait.
        Assert.Equal(CatalogSeederTests.SeedElements + 1, await database.Elements.CountAsync());
    }

    [Fact]
    public async Task A_multi_version_note_links_every_patch_and_fills_the_primary_one()
    {
        await SeedCatalogAsync();
        var note = await WithStoreAsync(store => store.ArchiveAsync(Raw(), CancellationToken.None));
        var bugfix = SampleNotes.Bugfix(note.SourceNoteId);
        var multi = bugfix with
        {
            Patches =
            [
                bugfix.Patches[0] with { Version = GameVersion.Parse("6.1.2"), Primary = false },
                bugfix.Patches[0] with { Version = GameVersion.Parse("6.1.3"), Primary = true },
            ],
        };

        await WithStoreAsync(store => store.ReplaceDerivedAsync(multi, CancellationToken.None));

        await using var database = CreateDbContext();
        Assert.Equal(["6.1.2", "6.1.3"], await database.Patches.OrderBy(patch => patch.VersionSort).Select(patch => patch.Slug).ToListAsync());
        Assert.Equal(2, await database.PatchNotes.CountAsync());
        Assert.All(await database.ChangeBlocks.Include(block => block.Patch).ToListAsync(), block => Assert.Equal("6.1.3", block.Patch!.Version));

        var known = await WithStoreAsync(store => store.LoadPatchesAsync(CancellationToken.None));
        Assert.Equal([GameVersion.Parse("6.1.2"), GameVersion.Parse("6.1.3")], known.Select(patch => patch.Version));
    }

    [Fact]
    public async Task The_data_version_follows_runs_that_changed_data()
    {
        await using var database = CreateDbContext();
        var reader = new DataVersionReader(database);
        Assert.Equal(0, await reader.GetCurrentAsync(CancellationToken.None));

        var changed = new RunTally();
        changed.NoteParsed();
        var first = await WithStoreAsync(store => store.StartRunAsync(IngestionRunKind.Collect, CancellationToken.None));
        await WithStoreAsync(store => store.CompleteRunAsync(first, changed, null, CancellationToken.None));
        var second = await WithStoreAsync(store => store.StartRunAsync(IngestionRunKind.Collect, CancellationToken.None));
        await WithStoreAsync(store => store.CompleteRunAsync(second, new RunTally(), "HttpRequestException: Steam indisponible", CancellationToken.None));

        Assert.Equal(first, await reader.GetCurrentAsync(CancellationToken.None));
        var failed = await database.IngestionRuns.SingleAsync(run => run.Id == second);
        Assert.Equal((IngestionRunStatus.Failed, false), (failed.Status, failed.ChangedData));
        Assert.Equal(_time.GetUtcNow(), failed.FinishedAt);
    }
}
