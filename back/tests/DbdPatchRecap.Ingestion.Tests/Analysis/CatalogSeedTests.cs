using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Tests.Support;

namespace DbdPatchRecap.Ingestion.Tests.Analysis;

/// <summary>Corrections que <c>tools/catalog/overrides.json</c> apporte au seed (referentiel.md §3, §6).</summary>
public sealed class CatalogSeedTests
{
    [Theory]
    [InlineData("This is Not Happening", "perk:this-is-not-happening", Role.Survivor)]
    [InlineData("Sloppy Butcher", "perk:sloppy-butcher", Role.Killer)]
    [InlineData("Deja Vu", "perk:deja-vu", Role.Survivor)]
    [InlineData("Monstrous Shrine", "perk:scourge-hook-monstrous-shrine", Role.Killer)]
    [InlineData("Hex: No One Escapes Death", "perk:hex-no-one-escapes-death", Role.Killer)]
    public void General_perks_are_catalog_perks_without_owner(string name, string key, Role role)
    {
        var entry = SeedCatalog.Create().Resolve(name);

        Assert.NotNull(entry);
        Assert.Equal((key, ElementKind.Perk, role, (string?)null, ElementOrigin.Catalog), (entry.Key, entry.Kind, entry.Role, entry.OwnerKey, entry.Origin));
    }

    [Fact]
    public void Every_general_perk_has_a_role() =>
        Assert.All(
            SeedCatalog.Snapshot.Elements.Where(entry => entry is { Kind: ElementKind.Perk, OwnerKey: null }),
            entry => Assert.NotNull(entry.Role));

    [Theory]
    [InlineData("killer:the-trickster")]
    [InlineData("survivor:yun-jin-lee")]
    public void A_character_re_released_with_a_new_chapter_keeps_its_original_release_date(string key)
    {
        var elements = SeedCatalog.Snapshot.Elements;

        var owned = elements.Where(entry => entry.Key == key || entry.OwnerKey == key).ToList();

        Assert.True(owned.Count >= 4, $"{key} : {owned.Count} éléments");
        Assert.All(owned, entry => Assert.Equal(new DateOnly(2021, 3, 30), entry.ReleaseDate));
    }

    [Fact]
    public void Powers_and_perks_share_the_release_date_of_their_character()
    {
        var byKey = SeedCatalog.Snapshot.Elements.ToDictionary(entry => entry.Key, StringComparer.Ordinal);

        var drifting = byKey.Values
            .Where(entry => entry.Kind is ElementKind.Power or ElementKind.Perk && entry.OwnerKey is { } owner && entry.ReleaseDate != byKey[owner].ReleaseDate)
            .Select(entry => entry.Key)
            .ToList();

        Assert.Empty(drifting);
    }
}
