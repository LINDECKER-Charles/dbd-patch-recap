using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Tests.Support;

namespace DbdPatchRecap.Ingestion.Tests.Analysis;

public sealed class ElementCatalogTests
{
    [Theory]
    [InlineData("The Dark Lord", "killer:dracula")]
    [InlineData("Dracula", "killer:dracula")]
    [InlineData("Terrifier", "killer:the-terrifier")]
    [InlineData("Art the Clown", "killer:the-terrifier")]
    [InlineData("the nurse", "killer:the-nurse")]
    [InlineData("Nurse", "killer:the-nurse")]
    [InlineData("DEAD HARD", "perk:dead-hard")]
    public void Names_resolve_ignoring_case_accents_and_the_article(string name, string key) =>
        Assert.Equal(key, SeedCatalog.Create().Resolve(name)?.Key);

    [Fact]
    public void Mentions_respect_capitalisation_and_prefer_the_longest_name()
    {
        var catalog = SeedCatalog.Create();
        catalog.Discover("Hope", ElementKind.Perk, Role.Survivor, null);
        catalog.Discover("Shattered Hope", ElementKind.Perk, Role.Killer, null);

        var mentions = catalog.FindMentions("Bots against The Singularity use Dead Hard and Shattered Hope; hope fades.").Select(entry => entry.Key).ToList();

        Assert.Equal(["killer:the-singularity", "perk:dead-hard", "perk:shattered-hope"], mentions);
    }

    [Fact]
    public void Same_addon_name_on_two_killers_gets_distinct_keys()
    {
        var catalog = SeedCatalog.Create();

        var first = catalog.Discover("Rusty Chains", ElementKind.Addon, Role.Killer, "killer:the-trapper");
        var second = catalog.Discover("Rusty Chains", ElementKind.Addon, Role.Killer, "killer:the-hillbilly");

        Assert.Equal("addon:rusty-chains", first.Key);
        Assert.Equal("addon:rusty-chains--the-hillbilly", second.Key);
        Assert.Same(first, catalog.Discover("Rusty Chains", ElementKind.Addon, Role.Killer, "killer:the-trapper"));
    }

    [Fact]
    public void Former_name_becomes_an_alias_and_replaces_its_discovered_twin()
    {
        var catalog = SeedCatalog.Create();
        var stale = catalog.Discover("Renewal", ElementKind.Perk, Role.Survivor, null);

        var next = catalog.Snapshot([new ElementAliasSignal("perk:second-wind", "Renewal")]);

        Assert.Null(next.Find(stale.Key));
        Assert.Equal("perk:second-wind", next.Resolve("Renewal")?.Key);
    }

    [Theory]
    [InlineData("Barbecue and Chili", "perk:barbecue-chili")]
    [InlineData("Monitor and Abuse", "perk:monitor-abuse")]
    [InlineData("Quick and Quiet", "perk:quick-quiet")]
    [InlineData("Bloodrush", "perk:blood-rush")]
    [InlineData("Scourge Hook: Hangman's Trick", "perk:hangman-s-trick")]
    [InlineData("Pain Resonance", "perk:scourge-hook-pain-resonance")]
    [InlineData("Michonne Grimes", "survivor:michonne")]
    public void Spelling_variants_resolve_to_the_catalog_element(string name, string key) =>
        Assert.Equal(key, SeedCatalog.Create().Resolve(name)?.Key);

    [Fact]
    public void An_exact_name_wins_over_a_loose_one()
    {
        var catalog = SeedCatalog.Create();

        Assert.Equal("killer:the-nemesis", catalog.Resolve("The Nemesis")?.Key);
        Assert.Equal("perk:nemesis", catalog.Resolve("Nemesis", ElementKind.Perk)?.Key);
    }

    [Fact]
    public void Loose_names_add_no_ambiguity_between_catalog_elements()
    {
        // Deux éléments de même forme lâche ne sont tolérés que s'ils partagent déjà un nom exact (« Nemesis »), départagé
        // par la résolution exacte avant toute forme lâche.
        var names = SeedCatalog.Snapshot.Elements
            .Where(entry => entry.Kind != ElementKind.Chapter)
            .SelectMany(entry => entry.Aliases.Prepend(entry.Name).Select(name => (Normalized: NameNormalizer.Normalize(name), entry.Key)))
            .Distinct()
            .ToList();
        var exact = names.GroupBy(name => name.Normalized).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();

        var collisions = names
            .Where(name => !exact.Contains(name.Normalized))
            .GroupBy(name => ElementCatalog.LooseName(name.Normalized))
            .Where(group => group.Select(name => name.Key).Distinct().Count() > 1)
            .Select(group => $"{group.Key}: {string.Join(", ", group.Select(name => name.Key))}")
            .ToList();

        Assert.Empty(collisions);
    }

    [Fact]
    public void A_full_name_finds_the_character_announced_by_first_name_only()
    {
        var catalog = SeedCatalog.Create();

        Assert.Equal("survivor:michonne", catalog.ResolveByFirstName("Michonne Grimes Junior", ElementKind.Survivor)?.Key);
        Assert.Equal("survivor:aurora-stardotter", catalog.ResolveByFirstName("Aurora", ElementKind.Survivor)?.Key);
    }

    [Fact]
    public void Mentions_read_spelling_variants_of_catalog_names()
    {
        var mentions = SeedCatalog.Create()
            .FindMentions("Fixed an issue with Barbecue & Chili, Monitor and Abuse and Pain Resonance.")
            .Select(entry => entry.Key)
            .ToList();

        Assert.Equal(["perk:barbecue-chili", "perk:monitor-abuse", "perk:scourge-hook-pain-resonance"], mentions);
    }

    [Theory]
    [InlineData("The Shape", "killer:the-shape", null, Role.Killer)]
    [InlineData("Michael Myers", "killer:the-shape", null, Role.Killer)]
    [InlineData("Evil Within", "power:the-shape", "killer:the-shape", Role.Killer)]
    [InlineData("Keep Them Waiting", "perk:keep-them-waiting", "killer:the-shape", Role.Killer)]
    [InlineData("Pinhead", "killer:the-cenobite", null, Role.Killer)]
    [InlineData("Summons of Pain", "power:the-cenobite", "killer:the-cenobite", Role.Killer)]
    [InlineData("Hex: Fortune's Fool", "perk:hex-fortune-s-fool", "killer:the-cenobite", Role.Killer)]
    [InlineData("Chucky", "killer:the-good-guy", null, Role.Killer)]
    [InlineData("Batteries Included", "perk:batteries-included", "killer:the-good-guy", Role.Killer)]
    [InlineData("Laurie Strode", "survivor:laurie-strode", null, Role.Survivor)]
    [InlineData("Will to Live", "perk:will-to-live", "survivor:laurie-strode", Role.Survivor)]
    public void Licensed_characters_absent_from_the_official_site_are_in_the_catalog(string name, string key, string? owner, Role role)
    {
        var entry = SeedCatalog.Create().Resolve(name);

        Assert.Equal(key, entry?.Key);
        Assert.Equal(owner, entry?.OwnerKey);
        Assert.Equal(role, entry?.Role);
        Assert.Equal(ElementOrigin.Catalog, entry?.Origin);
    }

    [Fact]
    public void An_ownerless_discovered_add_on_takes_the_killer_it_is_later_found_under()
    {
        var catalog = SeedCatalog.Create();
        var ownerless = catalog.Discover("Iridescent Photocard", ElementKind.Addon, null, null);

        var owned = catalog.Adopt(ownerless, "killer:the-trickster", Role.Killer);

        Assert.Equal("killer:the-trickster", owned.OwnerKey);
        Assert.Same(owned, catalog.Resolve("Iridescent Photo Card"));
        Assert.Same(owned, Assert.Single(catalog.Discovered));
        Assert.Same(owned, catalog.Adopt(owned, "killer:the-nurse", Role.Killer));
    }

    [Theory]
    [InlineData("Fizz-Spin Soda", "Fiz-Spin Soda")]
    [InlineData("Waiting for You Watch", "Waiting for You to Watch")]
    public void A_close_spelling_of_the_same_killer_s_add_on_is_that_add_on(string first, string variant)
    {
        var catalog = SeedCatalog.Create();
        var known = catalog.Discover(first, ElementKind.Addon, Role.Killer, "killer:the-trickster");

        Assert.Same(known, catalog.Discover(variant, ElementKind.Addon, Role.Killer, "killer:the-trickster"));
        Assert.Same(known, Assert.Single(catalog.Discovered));
    }

    [Theory]
    [InlineData("\"Order\" - Class I", "\"Order\" - Class II", "killer:the-doctor", "killer:the-doctor")]
    [InlineData("\"Discipline\" - Class II", "\"Discipline\" - Class III", "killer:the-doctor", "killer:the-doctor")]
    [InlineData("Mirror Shard", "Mirror Shards", "killer:the-shape", "killer:the-slasher")]
    [InlineData("Ink Egg", "Ink Eggs", "killer:the-artist", "killer:the-artist")]
    [InlineData("Jewelry", "Jewelry Box", "killer:the-shape", "killer:the-shape")]
    public void Distinct_add_ons_with_close_names_stay_apart(string first, string second, string firstOwner, string secondOwner)
    {
        var catalog = SeedCatalog.Create();
        var known = catalog.Discover(first, ElementKind.Addon, Role.Killer, firstOwner);

        Assert.NotSame(known, catalog.Discover(second, ElementKind.Addon, Role.Killer, secondOwner));
        Assert.Equal(2, catalog.Discovered.Count);
    }

    [Fact]
    public void Former_name_of_a_renamed_add_on_leaves_another_killer_s_add_on_alone()
    {
        var catalog = SeedCatalog.Create();
        var other = catalog.Discover("Pighouse Gloves", ElementKind.Addon, Role.Killer, "killer:the-pig");
        var renamed = catalog.Discover("High Speed Idler Screw", ElementKind.Addon, Role.Killer, "killer:the-hillbilly");

        var snapshot = catalog.Snapshot([new ElementAliasSignal(renamed.Key, "Pighouse Gloves")]);

        Assert.Equal(other.Key, snapshot.Find(other.Key)?.Key);
        Assert.Contains("Pighouse Gloves", snapshot.Find(renamed.Key)!.Aliases);
    }

    [Fact]
    public void An_ownerless_discovered_add_on_can_take_a_role_alone()
    {
        var catalog = SeedCatalog.Create();
        var ownerless = catalog.Discover("Gauze Roll", ElementKind.Addon, null, null);

        var survivor = catalog.Adopt(ownerless, null, Role.Survivor);

        Assert.Equal((null, Role.Survivor), (survivor.OwnerKey, survivor.Role));
        Assert.Same(survivor, catalog.Resolve("Gauze Roll"));
        Assert.Same(survivor, catalog.Adopt(survivor, null, Role.Survivor));
    }

    [Theory]
    [InlineData("While Wake Up! is active, you see the Exit Gates.", true)]
    [InlineData("Killer Wake Up time after controlling a Pod decreased to 0.5 seconds.", false)]
    [InlineData("The Wake Up interaction always takes 5 seconds.", false)]
    public void A_mixed_case_name_ending_with_an_exclamation_mark_is_cited_with_it(string text, bool cited) =>
        Assert.Equal(cited, SeedCatalog.Create().FindMentions(text).Any(entry => entry.Key == "perk:wake-up"));

    [Fact]
    public void An_all_caps_name_is_cited_without_its_exclamation_mark() =>
        Assert.Contains(SeedCatalog.Create().FindMentions("Fixed an issue where the ONE-TWO-THREE-FOUR perk would stack."), entry => entry.Key == "perk:one-two-three-four");

    [Theory]
    [InlineData("UX - Singularity's Podding and Controlling", "killer:the-singularity")]
    [InlineData("Killer - Skull Merchant", "killer:skull-merchant")]
    [InlineData("Nurse and Spirit Fixes", null)]
    [InlineData("Kindred spirit sightings", null)]
    public void A_title_names_a_single_killer_by_its_capitalised_short_name(string label, string? killer) =>
        Assert.Equal(killer, SeedCatalog.Create().FindKillerByShortName(label)?.Key);

    [Theory]
    [InlineData("Plunderer's Instinct", "plunderer-s-instinct")]
    [InlineData("Déjà Vu", "deja-vu")]
    [InlineData("Hex: No One Escapes Death", "hex-no-one-escapes-death")]
    public void Slug_follows_the_catalog_generator(string name, string slug) => Assert.Equal(slug, ElementCatalog.Slug(name));
}
