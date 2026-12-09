using System.Text.Json;
using DbdPatchRecap.Api.Tests.Fixtures;
using DbdPatchRecap.Infrastructure.Catalog;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DbdPatchRecap.Api.Tests.Integration.Read;

/// <summary>Règle Icône sur le vrai référentiel embarqué et le vrai index des icônes du jeu (ADR 0011, 0013).</summary>
public sealed class CatalogIconTests(PostgresFixture fixture) : ReadApiTestBase(fixture)
{
    [Theory]
    [InlineData("killer:the-shape", "/media/03-personnages/tueurs/the-shape/portrait.png", false)]
    [InlineData("survivor:laurie-strode", "/media/03-personnages/survivants/laurie-strode/portrait.png", false)]
    [InlineData("power:the-good-guy", "/media/05-pouvoirs/the-good-guy/playtime-s-over.gif", false)]
    [InlineData("power:the-cenobite", "/media/05-pouvoirs/the-cenobite/summons-of-pain.jpg", false)]
    [InlineData("perk:keep-them-waiting", "/media/04-perks/tueurs/the-shape/save-the-best-for-last.png", false)]
    [InlineData("perk:dark-sense", "/media/20-icones-jeu/survivor/iconPerks_darkSense.png", true)]
    [InlineData("perk:hope", "/media/20-icones-jeu/survivor/iconPerks_hope.png", true)]
    public async Task The_seeded_catalog_serves_licensed_visuals_and_game_icons(string key, string url, bool framed)
    {
        await using (var database = CreateDbContext())
        {
            await new CatalogSeeder(database).SeedAsync(CancellationToken.None);
        }

        await using var factory = Fixture.Factory.WithWebHostBuilder(builder => builder.UseSetting("Media:Enabled", "true"));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var response = await client.GetAsync("/api/elements");
        var elements = (await ReadJsonAsync(response)).GetProperty("elements").EnumerateArray();

        var icon = elements.Single(element => element.GetProperty("key").GetString() == key).GetProperty("icon");
        Assert.Equal(JsonValueKind.Object, icon.ValueKind);
        Assert.Equal(url, icon.GetProperty("url").GetString());
        Assert.Equal(framed, icon.GetProperty("framed").GetBoolean());
    }
}
