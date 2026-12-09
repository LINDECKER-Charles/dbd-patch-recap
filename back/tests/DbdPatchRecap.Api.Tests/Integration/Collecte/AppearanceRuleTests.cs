using System.Text.Json;
using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Api.Tests.Fixtures;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Infrastructure.Catalog;
using DbdPatchRecap.Infrastructure.Ingestion;
using DbdPatchRecap.Ingestion;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Runs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace DbdPatchRecap.Api.Tests.Integration.Collecte;

/// <summary>
/// Règle Nouveauté (docs/api.md) appliquée par le chargeur des données de référence : un élément apparaît à n'importe
/// quelle position du chemin d'un bloc <c>change</c> d'ajout placé sous un titre « New … », personnages compris.
/// </summary>
public sealed class AppearanceRuleTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private const string Survivor = "survivor:meg-thomas";
    private const string Perk = "perk:sprint-burst";
    private const string UnboundKey = "perk:unbound";
    private const string GhostFaceKey = "killer:the-ghost-face";
    private const string HaddieKey = "survivor:haddie-kaur";

    [Fact]
    public async Task A_character_that_only_owns_an_added_perk_appears_with_it()
    {
        await using (var database = CreateDbContext())
        {
            await new CatalogSeeder(database).SeedAsync(CancellationToken.None);
            var store = new EfIngestionStore(database, new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero)));
            var note = await store.ArchiveAsync(
                new RawNote(SourceKind.Steam, "401", "10.4.0 | Mid-Chapter Update", null, new DateTimeOffset(2026, 12, 1, 18, 0, 0, TimeSpan.Zero), "x", []),
                CancellationToken.None);
            await store.ReplaceDerivedAsync(ChapterNote(note.SourceNoteId), CancellationToken.None);
        }

        using var client = Fixture.Factory.CreateClient();
        var patches = await GetJsonAsync(client, "/api/patches");
        var patch = patches.GetProperty("patches").EnumerateArray().Single(entry => entry.GetProperty("id").GetString() == "10.4.0");
        var recap = await GetJsonAsync(client, "/api/recap?from=2026-12-01&to=2026-12-01");

        Assert.Equal(
            [("perk", 1), ("survivor", 1)],
            patch.GetProperty("newContent").EnumerateArray().Select(entry => (entry.GetProperty("kind").GetString(), entry.GetProperty("count").GetInt32())).Order());
        Assert.Equal(
            [Perk, Survivor],
            recap.GetProperty("newElements").EnumerateArray().Select(element => element.GetProperty("key").GetString()).Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// De bout en bout, avec le vrai parseur : l'API reconnaît la règle que l'ingestion pose sous un titre
    /// « New … » (<see cref="IntroductionRule.SectionNewRule"/> ↔ <c>NatureRules.SectionNew</c>, interne à
    /// l'ingestion), et un ajout décidé sur le verbe « Added … » ne fait apparaître personne (archive rejouée :
    /// The Ghost Face en 5.7.2 sous « Features », Haddie Kaur en 6.6.0 sous « Visual Update: Haddie Kaur »).
    /// Chaque ajout de ce genre qui rattache un élément par son chemin doit le laisser ancien ; il en faut au
    /// moins un pour que le test dise quelque chose, quel que soit le rattachement retenu par l'ingestion.
    /// </summary>
    [Fact]
    public async Task Only_the_additions_the_parser_places_under_a_new_title_introduce()
    {
        var publishedAt = new DateTimeOffset(2026, 12, 1, 18, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));
        const string Content =
            "[h2]New Killer: The Unknown[/h2][b]Perks[/b]\n[list]\n[*] Unbound\n[list]\n[*] This perk activates for 24/27/30 seconds after a Survivor becomes injured by any means.\n[/list]\n[/list]"
            + "[h2]Features[/h2][list][*]Added new chase music to The Ghost Face.[/list]"
            + "[h2]Visual Update: Haddie Kaur[/h2][list][*]Added blood to Prestige hair.[/list]";
        await using (var database = CreateDbContext())
        {
            await new CatalogSeeder(database).SeedAsync(CancellationToken.None);
            var store = new EfIngestionStore(database, time);
            var pipeline = new IngestionPipeline(
                new FakeSteam(new RawNote(SourceKind.Steam, "402", "10.4.0 | Mid-Chapter Update", null, publishedAt, Content, ["patchnotes"])),
                store,
                new NoteParser(),
                Microsoft.Extensions.Options.Options.Create(new IngestionOptions { HistoryFloor = DateOnly.FromDateTime(publishedAt.UtcDateTime) }),
                NullLogger<IngestionPipeline>.Instance);
            await new RunJournal(store).ExecuteAsync(IngestionRunKind.Collect, pipeline.CollectAsync, CancellationToken.None);
        }

        List<string> addedByVerb;
        await using (var database = CreateDbContext())
        {
            var additions = await database.ChangeBlocks
                .Where(block => block.Role == BlockRole.Change && block.Natures.Contains(Nature.Addition))
                .Select(block => new { Keys = block.Elements.Where(link => link.Link == ElementLinkKind.Path).Select(link => link.Element!.Key).ToList(), block.NatureRules })
                .ToListAsync();
            Assert.Contains(additions, block => block.Keys.Contains(UnboundKey) && block.NatureRules.Contains(IntroductionRule.SectionNewRule));
            addedByVerb = [.. additions.Where(block => !block.NatureRules.Contains(IntroductionRule.SectionNewRule)).SelectMany(block => block.Keys).Distinct()];
        }

        using var client = Fixture.Factory.CreateClient();
        var recap = await GetJsonAsync(client, "/api/recap?from=2026-12-01&to=2026-12-01");
        var newElements = recap.GetProperty("newElements").EnumerateArray().Select(element => element.GetProperty("key").GetString()!).ToList();

        Assert.Contains(UnboundKey, newElements);
        Assert.NotEmpty(addedByVerb);
        Assert.Subset(new HashSet<string>([GhostFaceKey, HaddieKey]), addedByVerb.ToHashSet());
        Assert.Empty(addedByVerb.Intersect(newElements));
    }

    private static ParsedNote ChapterNote(long sourceNoteId) =>
        new(
            sourceNoteId,
            ParserVersion: 1,
            Patches: [new ParsedPatch(GameVersion.Parse("10.4.0"), Channel.Live, PatchType.MidChapter, null, null, new DateOnly(2026, 12, 1), true, NoteKind.Main, Primary: true)],
            Sections: [new ParsedSection(1, null, "New Survivor Perks", ["New Survivor Perks"], BlockRole.Change, Category.NewContent, null)],
            Blocks:
            [
                new ParsedBlock(
                    1, 1, BlockRole.Change, Category.NewContent, null, [Nature.Addition], ["section_new"], null, false, false,
                    [new ParsedLine(0, 0, "Sprint Burst", LineStatus.Context, null, false, true)],
                    [new ElementLink(Survivor, "owner"), new ElementLink(Perk, "heading")],
                    []),
            ],
            ElementStates: [],
            DiscoveredElements: []);

    private static async Task<JsonElement> GetJsonAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{path} : {(int)response.StatusCode} {body}");
        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }
}
