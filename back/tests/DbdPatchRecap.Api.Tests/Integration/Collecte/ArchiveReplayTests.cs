using DbdPatchRecap.Api.Tests.Fixtures;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Catalog;
using DbdPatchRecap.Infrastructure.Ingestion;
using DbdPatchRecap.Ingestion.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace DbdPatchRecap.Api.Tests.Integration.Collecte;

/// <summary>Rejeu complet : le référentiel repart du seed, les découvertes que l'analyse ne redonne plus disparaissent.</summary>
public sealed class ArchiveReplayTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private const string DiscoveredKiller = "killer:the-fictional-slasher";
    private const string DiscoveredAddon = "addon:hard-hitter--the-fictional-slasher";
    private const string KeptPerk = "perk:kept-perk";

    private static readonly DateTimeOffset PublishedAt = new(2026, 12, 1, 18, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));

    private static readonly DiscoveredElement[] FirstDiscoveries =
    [
        new(DiscoveredKiller, ElementKind.Killer, "The Fictional Slasher", Role.Killer, null),
        new(DiscoveredAddon, ElementKind.Addon, "Hard Hitter", Role.Killer, DiscoveredKiller),
    ];

    private async Task<(long First, long Second)> ArchiveTwoNotesAsync()
    {
        await using var database = CreateDbContext();
        await new CatalogSeeder(database).SeedAsync(CancellationToken.None);
        var store = new EfIngestionStore(database, _time);
        var first = await store.ArchiveAsync(CollecteNotes.Bugfix("101", "10.3.1", PublishedAt), CancellationToken.None);
        var second = await store.ArchiveAsync(CollecteNotes.Bugfix("102", "10.3.2", PublishedAt.AddDays(1)), CancellationToken.None);
        return (first.SourceNoteId, second.SourceNoteId);
    }

    private async Task ReplayAsync(params ParsedNote[] notes)
    {
        await using var database = CreateDbContext();
        var store = new EfIngestionStore(database, _time);
        await store.ExecuteAtomicallyAsync(
            async token =>
            {
                await store.ReplaceArchiveDerivedAsync(1, notes, token);
                return true;
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task Discoveries_the_analysis_no_longer_gives_are_purged_owner_after_its_addons()
    {
        var (first, second) = await ArchiveTwoNotesAsync();
        await ReplayAsync(
            CollecteNotes.Parsed(first, "10.3.1", [new ElementLink(DiscoveredKiller, "heading"), new ElementLink(DiscoveredAddon, "heading")], FirstDiscoveries),
            CollecteNotes.Parsed(second, "10.3.2", [new ElementLink(KeptPerk, "heading")], [new DiscoveredElement(KeptPerk, ElementKind.Perk, "Kept Perk", Role.Survivor, null)]));
        long keptId;
        await using (var database = CreateDbContext())
        {
            Assert.Equal(3, await database.Elements.CountAsync(element => element.Origin == ElementOrigin.Discovered));
            keptId = (await database.Elements.SingleAsync(element => element.Key == KeptPerk)).Id;
        }

        // Règles corrigées : la note 1 ne découvre plus rien, la note 2 redonne le perk avec un autre rôle.
        await ReplayAsync(
            CollecteNotes.Parsed(first, "10.3.1", [new ElementLink("perk:sprint-burst", "heading")], []),
            CollecteNotes.Parsed(second, "10.3.2", [new ElementLink(KeptPerk, "heading")], [new DiscoveredElement(KeptPerk, ElementKind.Perk, "Kept Perk", Role.Killer, null)]));

        await using var check = CreateDbContext();
        var discovered = await check.Elements.Where(element => element.Origin == ElementOrigin.Discovered).ToListAsync();
        var kept = Assert.Single(discovered);
        Assert.Equal((KeptPerk, keptId, Role.Killer), (kept.Key, kept.Id, kept.Role));
    }

    [Fact]
    public async Task A_note_whose_analysis_failed_keeps_its_data_and_its_discoveries()
    {
        var (first, second) = await ArchiveTwoNotesAsync();
        await ReplayAsync(
            CollecteNotes.Parsed(first, "10.3.1", [new ElementLink(DiscoveredKiller, "heading")], [FirstDiscoveries[0]]),
            CollecteNotes.Parsed(second, "10.3.2", [new ElementLink("perk:sprint-burst", "heading")], []));

        // L'analyse de la note 1 échoue : elle est absente du rejeu.
        await ReplayAsync(CollecteNotes.Parsed(second, "10.3.2", [new ElementLink("perk:sprint-burst", "heading")], []));

        await using var database = CreateDbContext();
        Assert.Equal(1, await database.ChangeBlocks.CountAsync(block => block.SourceNoteId == first));
        Assert.True(await database.Elements.AnyAsync(element => element.Key == DiscoveredKiller));
    }

    [Fact]
    public async Task Former_names_found_in_notes_are_recomputed_and_never_fed_back_to_the_analysis()
    {
        var (first, _) = await ArchiveTwoNotesAsync();
        await ReplayAsync(CollecteNotes.Parsed(
            first,
            "10.3.1",
            [new ElementLink(KeptPerk, "heading")],
            [new DiscoveredElement(KeptPerk, ElementKind.Perk, "Kept Perk", Role.Survivor, null)],
            [new ElementAliasSignal("perk:sprint-burst", "Mistaken Former Name")]));

        await using (var database = CreateDbContext())
        {
            var snapshot = await new EfIngestionStore(database, _time).LoadCatalogAsync(CancellationToken.None);
            Assert.DoesNotContain(snapshot.Elements, entry => entry.Origin == ElementOrigin.Discovered);
            Assert.DoesNotContain("Mistaken Former Name", snapshot.Elements.Single(entry => entry.Key == "perk:sprint-burst").Aliases);
            Assert.Equal(1, await database.ElementAliases.CountAsync(alias => alias.Source == AliasSource.Discovered));
        }

        await ReplayAsync(CollecteNotes.Parsed(first, "10.3.1", [new ElementLink("perk:sprint-burst", "heading")], []));

        await using var check = CreateDbContext();
        Assert.Equal(0, await check.ElementAliases.CountAsync(alias => alias.Source == AliasSource.Discovered));
        Assert.False(await check.Elements.AnyAsync(element => element.Origin == ElementOrigin.Discovered));
        Assert.True(await check.ElementAliases.AnyAsync(alias => alias.Source == AliasSource.Catalog));
    }

    [Fact]
    public async Task A_former_name_homonymous_to_the_french_name_takes_its_row_and_keeps_it()
    {
        var (first, _) = await ArchiveTwoNotesAsync();
        await ReplayAsync(CollecteNotes.Parsed(
            first,
            "10.3.1",
            [new ElementLink("perk:sprint-burst", "heading")],
            [],
            [new ElementAliasSignal("perk:sprint-burst", "Course Effrenee")]));

        await using (var database = CreateDbContext())
        {
            await new CatalogSeeder(database).SeedAsync(CancellationToken.None);
        }

        await using var check = CreateDbContext();
        var alias = await check.ElementAliases.SingleAsync(alias => alias.Element!.Key == "perk:sprint-burst" && alias.Normalized == "course effrenee");
        Assert.Equal(("Course Effrenee", AliasSource.Discovered), (alias.Alias, alias.Source));
        Assert.False(await check.ElementAliases.AnyAsync(alias => alias.Element!.Key == "perk:sprint-burst" && alias.Source == AliasSource.French));
    }
}
