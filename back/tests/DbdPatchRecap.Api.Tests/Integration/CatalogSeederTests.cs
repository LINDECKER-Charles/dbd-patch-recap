using DbdPatchRecap.Api.Tests.Fixtures;
using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Catalog;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Api.Tests.Integration;

public sealed class CatalogSeederTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    /// <summary>Éléments de tools/catalog/catalog.seed.json, embarqué par l'infrastructure.</summary>
    internal const int SeedElements = 567;

    private async Task<CatalogSeedReport> SeedAsync()
    {
        await using var database = CreateDbContext();
        return await new CatalogSeeder(database).SeedAsync(CancellationToken.None);
    }

    [Fact]
    public async Task The_embedded_catalog_loads_every_element_with_its_owner()
    {
        var report = await SeedAsync();

        await using var database = CreateDbContext();
        Assert.Equal(SeedElements, report.Elements);
        Assert.Equal(SeedElements, report.Inserted);
        Assert.Equal(SeedElements, await database.Elements.CountAsync());
        Assert.Equal(327, await database.Elements.CountAsync(element => element.Kind == ElementKind.Perk));
        // Perks générales (Kindred, Sloppy Butcher…) : sans propriétaire, mais toujours avec un rôle.
        Assert.Equal(27, await database.Elements.CountAsync(element => element.Kind == ElementKind.Perk && element.OwnerId == null));
        Assert.Equal(0, await database.Elements.CountAsync(element => element.Kind == ElementKind.Perk && element.Role == null));
        Assert.Equal(0, await database.Elements.CountAsync(element => element.Kind == ElementKind.Power && element.OwnerId == null));
        Assert.All(await database.Elements.ToListAsync(), element => Assert.Equal(ElementOrigin.Catalog, element.Origin));
    }

    [Fact]
    public async Task Catalog_fields_media_and_aliases_are_stored_as_given()
    {
        await SeedAsync();

        await using var database = CreateDbContext();
        var pig = await database.Elements.Include(element => element.Aliases).SingleAsync(element => element.Key == "killer:the-pig");
        var chapter = await database.Elements.SingleAsync(element => element.Key == "chapter:a-binding-of-kin");
        var realm = await database.Elements.SingleAsync(element => element.Key == "realm:autohaven-wreckers");

        Assert.Equal("the-pig", pig.Slug);
        Assert.Equal(Role.Killer, pig.Role);
        Assert.Equal("the pig", pig.NormalizedName);
        Assert.Contains(pig.Aliases, alias => alias.Alias == "Amanda Young" && alias.Normalized == "amanda young" && alias.Source == AliasSource.Catalog);
        Assert.NotNull(pig.Media.Portrait);
        Assert.Equal("18", chapter.ChapterNumber);
        Assert.Equal("07-chapitres/18-a-binding-of-kin/keyart.jpg", chapter.Media.Keyart);
        Assert.Equal(new DateOnly(2020, 12, 1), chapter.ReleaseDate);
        Assert.Equal(5, realm.Media.Views.Count);
    }

    [Fact]
    public async Task Licensed_additions_carry_their_official_visuals_from_the_fund()
    {
        await SeedAsync();

        await using var database = CreateDbContext();
        var media = await database.Elements
            .Where(element => element.Key == "killer:the-shape" || element.Key == "power:the-good-guy" || element.Key == "perk:keep-them-waiting")
            .ToDictionaryAsync(element => element.Key, element => element.Media);

        Assert.Equal("03-personnages/tueurs/the-shape/portrait.png", media["killer:the-shape"].Portrait);
        Assert.Equal("05-pouvoirs/the-good-guy/playtime-s-over.gif", media["power:the-good-guy"].Icon);
        // Perk renommée à la fin de la licence : icône officielle d'avant le renommage (ADR 0013).
        Assert.Equal("04-perks/tueurs/the-shape/save-the-best-for-last.png", media["perk:keep-them-waiting"].Icon);
    }

    [Fact]
    public async Task An_existing_element_gains_the_visuals_added_to_the_catalog()
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            var shape = await database.Elements.SingleAsync(element => element.Key == "killer:the-shape");
            shape.Media = ElementMedia.None;
            await database.SaveChangesAsync();
        }

        var report = await SeedAsync();

        await using var check = CreateDbContext();
        var media = await check.Elements.Where(element => element.Key == "killer:the-shape").Select(element => element.Media).SingleAsync();
        Assert.Equal("03-personnages/tueurs/the-shape/portrait.png", media.Portrait);
        Assert.Equal(1, report.Updated);
        Assert.False((await SeedAsync()).ChangedData);
    }

    [Fact]
    public async Task Seeding_twice_changes_nothing()
    {
        await SeedAsync();
        await using var before = CreateDbContext();
        var aliases = await before.ElementAliases.CountAsync();

        var second = await SeedAsync();

        await using var after = CreateDbContext();
        Assert.False(second.ChangedData);
        Assert.Equal((0, 0, 0), (second.Inserted, second.Updated, second.AliasesAdded));
        Assert.Equal(SeedElements, await after.Elements.CountAsync());
        Assert.Equal(aliases, await after.ElementAliases.CountAsync());
    }

    [Fact]
    public async Task A_discovered_element_entering_the_catalog_is_promoted()
    {
        await using (var database = CreateDbContext())
        {
            var shape = new Element { Key = "killer:the-shape", Kind = ElementKind.Killer, Slug = "the-shape", Name = "The Shape", NormalizedName = "the shape", Origin = ElementOrigin.Discovered };
            shape.Aliases.Add(new ElementAlias { Alias = "The Boogeyman", Normalized = "the boogeyman", Source = AliasSource.Discovered });
            database.Elements.Add(shape);
            database.Elements.Add(new Element { Key = "perk:keep-them-waiting", Kind = ElementKind.Perk, Slug = "keep-them-waiting", Name = "Keep Them Waiting", NormalizedName = "keep them waiting", Origin = ElementOrigin.Discovered });
            await database.SaveChangesAsync();
        }

        var report = await SeedAsync();
        var second = await SeedAsync();

        await using var check = CreateDbContext();
        var promoted = await check.Elements.Include(element => element.Aliases).SingleAsync(element => element.Key == "killer:the-shape");
        var perk = await check.Elements.Include(element => element.Owner).SingleAsync(element => element.Key == "perk:keep-them-waiting");
        Assert.Equal((2, SeedElements - 2), (report.Promoted, report.Inserted));
        Assert.Equal(ElementOrigin.Catalog, promoted.Origin);
        Assert.Equal(Role.Killer, promoted.Role);
        Assert.Contains(promoted.Aliases, alias => alias.Alias == "Michael Myers" && alias.Source == AliasSource.Catalog);
        Assert.Contains(promoted.Aliases, alias => alias.Alias == "The Boogeyman" && alias.Source == AliasSource.Discovered);
        Assert.Equal(("killer:the-shape", ElementOrigin.Catalog), (perk.Owner?.Key, perk.Origin));
        Assert.False(second.ChangedData);
    }

    [Fact]
    public async Task Normalized_forms_follow_the_current_normalizer()
    {
        await SeedAsync();
        long id;
        await using (var database = CreateDbContext())
        {
            var perk = await database.Elements.Include(element => element.Aliases).SingleAsync(element => element.Key == "perk:barbecue-chili");
            id = perk.Id;
            perk.NormalizedName = "barbecue chili";
            perk.Aliases.Add(new ElementAlias { Alias = "BBQ & Chili", Normalized = "bbq chili", Source = AliasSource.Discovered });
            perk.Aliases.Add(new ElementAlias { Alias = "BBQ and Chili", Normalized = "bbq and chili", Source = AliasSource.Discovered });
            var discovered = new Element { Key = "perk:barbecue-and-chili", Kind = ElementKind.Perk, Slug = "barbecue-and-chili", Name = "Barbecue & Chili", NormalizedName = "barbecue chili", Origin = ElementOrigin.Discovered };
            database.Elements.Add(discovered);
            await database.SaveChangesAsync();
        }

        var report = await SeedAsync();

        await using var check = CreateDbContext();
        var renormalized = await check.Elements.Include(element => element.Aliases).SingleAsync(element => element.Id == id);
        var twin = await check.Elements.SingleAsync(element => element.Key == "perk:barbecue-and-chili");
        Assert.True(report.Updated >= 2);
        Assert.Equal("barbecue and chili", renormalized.NormalizedName);
        Assert.Equal("barbecue and chili", twin.NormalizedName);
        Assert.Equal("BBQ & Chili", Assert.Single(renormalized.Aliases, alias => alias.Normalized == "bbq and chili").Alias);
        Assert.False((await SeedAsync()).ChangedData);
    }

    [Fact]
    public async Task The_french_name_is_a_searchable_alias_only_when_it_differs()
    {
        await SeedAsync();

        await using var database = CreateDbContext();
        var elements = await database.Elements.Include(element => element.Aliases).ToListAsync();
        var sprintBurst = elements.Single(element => element.Key == "perk:sprint-burst");
        var meg = elements.Single(element => element.Key == "survivor:meg-thomas");
        var pig = elements.Single(element => element.Key == "killer:the-pig");
        Assert.Equal(("Course effrénée", "course effrenee"), FrenchAlias(sprintBurst));
        Assert.Equal(("Le Cochon", "le cochon"), FrenchAlias(pig));
        Assert.Equal("Meg Thomas", meg.NameFr);
        Assert.DoesNotContain(meg.Aliases, alias => alias.Source == AliasSource.French);
        Assert.All(
            elements.SelectMany(element => element.Aliases.Where(alias => alias.Source == AliasSource.French), (element, alias) => (element, alias)),
            pair =>
            {
                Assert.Equal(pair.element.NameFr, pair.alias.Alias);
                Assert.NotEqual(pair.element.NormalizedName, pair.alias.Normalized);
                Assert.Null(pair.alias.UntilPatchId);
            });

        static (string, string) FrenchAlias(Element element)
        {
            var alias = Assert.Single(element.Aliases, alias => alias.Source == AliasSource.French);
            return (alias.Alias, alias.Normalized);
        }
    }

    [Fact]
    public async Task A_stale_french_name_is_replaced_by_the_catalog_one()
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            var french = await database.ElementAliases.SingleAsync(alias => alias.Element!.Key == "perk:sprint-burst" && alias.Source == AliasSource.French);
            french.Alias = "Ancienne traduction";
            french.Normalized = "ancienne traduction";
            await database.SaveChangesAsync();
        }

        var report = await SeedAsync();

        await using var check = CreateDbContext();
        var aliases = await check.ElementAliases.Where(alias => alias.Element!.Key == "perk:sprint-burst" && alias.Source == AliasSource.French).ToListAsync();
        Assert.Equal("Course effrénée", Assert.Single(aliases).Alias);
        Assert.Equal((1, 1), (report.Updated, report.AliasesAdded));
        Assert.False((await SeedAsync()).ChangedData);
    }

    [Fact]
    public async Task A_catalog_alias_takes_over_a_homonymous_french_name()
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            // Comme si « Terrifier » était entré au référentiel après son nom français.
            var alias = await database.ElementAliases.SingleAsync(alias => alias.Element!.Key == "killer:the-terrifier" && alias.Normalized == "terrifier");
            alias.Source = AliasSource.French;
            await database.SaveChangesAsync();
        }

        var report = await SeedAsync();

        await using var check = CreateDbContext();
        var aliases = await check.ElementAliases.Where(alias => alias.Element!.Key == "killer:the-terrifier" && alias.Normalized == "terrifier").ToListAsync();
        Assert.Equal(AliasSource.Catalog, Assert.Single(aliases).Source);
        Assert.False(await check.ElementAliases.AnyAsync(alias => alias.Element!.Key == "killer:the-terrifier" && alias.Source == AliasSource.French));
        Assert.Equal(1, report.AliasesAdded);
        Assert.False((await SeedAsync()).ChangedData);
    }

    [Fact]
    public async Task A_renamed_catalog_element_keeps_its_former_name_as_alias()
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            var perk = await database.Elements.SingleAsync(element => element.Key == "perk:sprint-burst");
            perk.Name = "Former Sprint Burst";
            await database.SaveChangesAsync();
        }

        var report = await SeedAsync();

        await using var check = CreateDbContext();
        var renamed = await check.Elements.Include(element => element.Aliases).SingleAsync(element => element.Key == "perk:sprint-burst");
        Assert.Equal(1, report.Updated);
        Assert.Equal("Sprint Burst", renamed.Name);
        Assert.Contains(renamed.Aliases, alias => alias.Alias == "Former Sprint Burst");
    }
}
