using System.Net;
using System.Text.Json;
using DbdPatchRecap.Api.Tests.Fixtures;
using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Tests.Integration.Read;

public sealed class ElementEndpointTests(PostgresFixture fixture) : ReadApiTestBase(fixture)
{
    [Fact]
    public async Task Elements_of_a_kind_are_listed_by_name()
    {
        await SeedAsync();

        var list = await GetJsonAsync("/api/elements?kind=perk");
        var all = await GetJsonAsync("/api/elements");

        Assert.Equal(["Final Verdict", "Quick Gambit", "Sprint Burst"], Strings(list.GetProperty("elements"), "name"));
        Assert.Equal(8, all.GetProperty("elements").GetArrayLength());
    }

    [Fact]
    public async Task An_unknown_kind_filter_is_an_invalid_query()
    {
        var problem = await GetProblemAsync("/api/elements?kind=banana", HttpStatusCode.BadRequest);

        Assert.Equal("invalid-query", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_element_card_gives_state_history_and_first_appearance()
    {
        await SeedAsync();

        var card = await GetJsonAsync("/api/elements/perk/sprint-burst");

        Assert.Equal("perk:sprint-burst", card.GetProperty("element").GetProperty("key").GetString());
        Assert.Equal("survivor:meg-thomas", card.GetProperty("owner").GetProperty("key").GetString());
        Assert.Equal("10.1.0", card.GetProperty("firstSeen").GetProperty("id").GetString());
        Assert.Equal("6.0.1", card.GetProperty("documentedSince").GetString());
        Assert.Equal("Sprint Burst, an official summary.", card.GetProperty("officialSummary").GetProperty("en").GetString());
        Assert.Equal(JsonValueKind.Null, card.GetProperty("officialSummary").GetProperty("fr").ValueKind);

        var current = card.GetProperty("currentState");
        Assert.Equal(JsonValueKind.Null, card.GetProperty("currentStateGap").ValueKind);
        Assert.Equal("10.2.1", current.GetProperty("patch").GetProperty("id").GetString());
        Assert.Equal(RecapDataset.SprintBurstThird.Split('\n'), current.GetProperty("lines").EnumerateArray().Select(line => line.GetString()));

        var history = card.GetProperty("history").EnumerateArray().ToList();
        Assert.Equal(["10.2.1", "10.2.0", "10.2.0-ptb", "10.1.0"], history.Select(entry => entry.GetProperty("patch").GetProperty("id").GetString()));
        var chapter = history[1];
        Assert.Equal(["change"], chapter.GetProperty("blocks").EnumerateArray().Select(block => block.GetProperty("role").GetString()));
        Assert.Equal(["bugfix"], chapter.GetProperty("mentions").EnumerateArray().Select(block => block.GetProperty("role").GetString()));
        Assert.Equal(["unclassified"], chapter.GetProperty("natures").EnumerateArray().Select(nature => nature.GetString()));

        var media = card.GetProperty("media");
        Assert.Equal(JsonValueKind.Null, media.GetProperty("portrait").ValueKind);
        Assert.Equal(0, media.GetProperty("views").GetArrayLength());
    }

    [Fact]
    public async Task A_killer_card_lists_its_children_and_a_renamed_perk_its_former_names()
    {
        await SeedAsync();

        var killer = await GetJsonAsync("/api/elements/killer/the-executioner");
        var perk = await GetJsonAsync("/api/elements/perk/quick-gambit");

        var children = Assert.Single(killer.GetProperty("children").EnumerateArray());
        Assert.Equal("perk", children.GetProperty("kind").GetString());
        Assert.Equal(["Final Verdict"], Strings(children.GetProperty("elements"), "name"));
        Assert.Equal(JsonValueKind.Null, killer.GetProperty("currentState").ValueKind);
        Assert.Equal("undocumented", killer.GetProperty("currentStateGap").GetString());

        var alias = Assert.Single(perk.GetProperty("aliases").EnumerateArray());
        Assert.Equal("Bitter Gambit", alias.GetProperty("name").GetString());
        Assert.Equal("10.2.1", alias.GetProperty("until").GetProperty("id").GetString());
    }

    [Fact]
    public async Task A_former_slug_redirects_permanently_to_the_current_one()
    {
        await SeedAsync();
        using var client = CreateClient();

        using var card = await client.GetAsync("/api/elements/perk/bitter-gambit");
        using var net = await client.GetAsync("/api/elements/perk/bitter-gambit/net?from=2026-09-01&to=2026-11-30");

        Assert.Equal(HttpStatusCode.MovedPermanently, card.StatusCode);
        Assert.Equal("/api/elements/perk/quick-gambit", card.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.MovedPermanently, net.StatusCode);
        Assert.Equal("/api/elements/perk/quick-gambit/net?from=2026-09-01&to=2026-11-30", net.Headers.Location?.OriginalString);
        Assert.False(card.Headers.Contains("ETag"));
    }

    [Fact]
    public async Task A_french_name_is_neither_a_former_name_nor_a_former_slug()
    {
        await SeedAsync();
        using var client = CreateClient();

        var perk = await GetJsonAsync("/api/elements/perk/sprint-burst");
        using var french = await client.GetAsync("/api/elements/perk/course-effrenee");

        Assert.Equal(RecapDataset.SprintBurstFrench, perk.GetProperty("element").GetProperty("nameFr").GetString());
        Assert.Empty(perk.GetProperty("aliases").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, french.StatusCode);
    }

    [Fact]
    public async Task A_full_text_superseded_by_a_later_partial_change_is_not_the_current_state()
    {
        await SeedAsync();

        var card = await GetJsonAsync("/api/elements/perk/final-verdict");

        Assert.Equal(JsonValueKind.Null, card.GetProperty("currentState").ValueKind);
        Assert.Equal("outdated", card.GetProperty("currentStateGap").GetString());
        Assert.Equal("10.2.0", card.GetProperty("firstSeen").GetProperty("id").GetString());
    }

    [Theory]
    [InlineData("/api/elements/PERK/bitter-gambit", "/api/elements/perk/quick-gambit")]
    [InlineData("/api/elements/perk/judges-verdict", "/api/elements/perk/final-verdict")]
    [InlineData("/api/elements/map/coldwind-farm--rancid-slaughterhouse", "/api/elements/map/coldwind-farm--rancid-abattoir")]
    public async Task Former_slugs_follow_the_catalog_slug_rule_and_ignore_case(string path, string location)
    {
        var dataset = await SeedAsync();
        await using (var database = CreateDbContext())
        {
            var realm = new Element { Key = "realm:coldwind-farm", Kind = ElementKind.Realm, Slug = "coldwind-farm", Name = "Coldwind Farm", NormalizedName = "coldwind farm", Media = ElementMedia.None, Origin = ElementOrigin.Catalog };
            var map = new Element { Key = "map:coldwind-farm--rancid-abattoir", Kind = ElementKind.Map, Slug = "coldwind-farm--rancid-abattoir", Name = "Rancid Abattoir", NormalizedName = "rancid abattoir", Owner = realm, Media = ElementMedia.None, Origin = ElementOrigin.Catalog };
            database.Elements.AddRange(realm, map);
            database.ElementAliases.Add(new ElementAlias { Element = map, Alias = "Rancid Slaughterhouse", Normalized = "rancid slaughterhouse", Source = AliasSource.Discovered });
            database.ElementAliases.Add(new ElementAlias { ElementId = dataset.FinalVerdict.Id, Alias = "Judge’s Verdict", Normalized = "judge s verdict", Source = AliasSource.Discovered });
            await database.SaveChangesAsync();
        }

        using var client = CreateClient();
        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.Equal(location, response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_element_kind_ignores_case()
    {
        await SeedAsync();

        var card = await GetJsonAsync("/api/elements/Perk/sprint-burst");

        Assert.Equal("perk:sprint-burst", card.GetProperty("element").GetProperty("key").GetString());
    }

    [Theory]
    [InlineData("/api/elements/perk/does-not-exist")]
    [InlineData("/api/elements/banana/sprint-burst")]
    [InlineData("/api/elements/killer/sprint-burst")]
    [InlineData("/api/elements/perk/does-not-exist/net?from=2026-09-01")]
    public async Task An_unknown_element_is_not_found(string path)
    {
        await SeedAsync();

        var problem = await GetProblemAsync(path, HttpStatusCode.NotFound);

        Assert.Equal("not-found", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task First_appearance_ignores_path_links_of_excluded_roles_like_the_history()
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            await RecapDataset.SeedPtbDeltaOnlyElementAsync(database);
        }

        var card = await GetJsonAsync("/api/elements/map/toba-landing");

        Assert.Equal(JsonValueKind.Null, card.GetProperty("firstSeen").ValueKind);
        Assert.Equal(0, card.GetProperty("history").GetArrayLength());
    }

    [Fact]
    public async Task Net_state_diffs_the_last_text_before_the_interval_against_the_last_one_inside()
    {
        await SeedAsync();

        var net = await GetJsonAsync("/api/elements/perk/sprint-burst/net?from=2026-10-01&to=2026-10-31");

        var before = net.GetProperty("before");
        var after = net.GetProperty("after");
        Assert.Equal("10.1.0", before.GetProperty("patch").GetProperty("id").GetString());
        Assert.Equal("10.2.1", after.GetProperty("patch").GetProperty("id").GetString());
        Assert.Equal(RecapDataset.SprintBurstFirst, Concatenate(before));
        Assert.Equal(RecapDataset.SprintBurstThird, Concatenate(after));
        Assert.Equal(["3", "60"], Texts(before, "delete"));
        Assert.Equal(["2", "50"], Texts(after, "insert"));
        Assert.DoesNotContain("insert", Ops(before));
        Assert.DoesNotContain("delete", Ops(after));
        Assert.Equal(["10.2.0", "10.2.1"], net.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("patch").GetProperty("id").GetString()));
        Assert.Equal("6.0.1", net.GetProperty("documentedSince").GetString());
    }

    [Fact]
    public async Task Net_state_without_a_text_before_the_interval_returns_the_other_side_unmarked()
    {
        await SeedAsync();

        var net = await GetJsonAsync("/api/elements/perk/sprint-burst/net?from=2026-08-01&to=2026-09-30");

        Assert.Equal(JsonValueKind.Null, net.GetProperty("before").ValueKind);
        var after = net.GetProperty("after");
        Assert.Equal("10.1.0", after.GetProperty("patch").GetProperty("id").GetString());
        Assert.Equal(["equal"], Ops(after).Distinct());
        Assert.Equal(RecapDataset.SprintBurstFirst, Concatenate(after));
    }

    [Fact]
    public async Task Net_state_with_ptb_adds_ptb_steps_but_keeps_live_texts()
    {
        await SeedAsync();

        var net = await GetJsonAsync("/api/elements/perk/sprint-burst/net?from=2026-09-20&to=2026-10-31&includePtb=true");

        Assert.Equal("10.1.0", net.GetProperty("before").GetProperty("patch").GetProperty("id").GetString());
        Assert.Equal("10.2.1", net.GetProperty("after").GetProperty("patch").GetProperty("id").GetString());
        Assert.Equal(["10.2.0-ptb", "10.2.0", "10.2.1"], net.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("patch").GetProperty("id").GetString()));
    }

    [Fact]
    public async Task Net_state_of_an_element_introduced_in_the_interval_says_so()
    {
        await SeedAsync();

        var net = await GetJsonAsync("/api/elements/perk/final-verdict/net?from=2026-10-01&to=2026-10-10");

        Assert.Equal(JsonValueKind.Null, net.GetProperty("before").ValueKind);
        Assert.Equal("introduced", net.GetProperty("beforeGap").GetString());
        Assert.Equal("10.2.0", net.GetProperty("introducedIn").GetProperty("id").GetString());
        Assert.Equal("10.2.0", net.GetProperty("after").GetProperty("patch").GetProperty("id").GetString());
        Assert.Equal(JsonValueKind.Null, net.GetProperty("afterGap").ValueKind);
    }

    [Fact]
    public async Task Net_state_drops_a_full_text_superseded_inside_the_interval()
    {
        await SeedAsync();

        var net = await GetJsonAsync("/api/elements/perk/final-verdict/net?from=2026-10-01&to=2026-11-30");

        Assert.Equal(JsonValueKind.Null, net.GetProperty("after").ValueKind);
        Assert.Equal("outdated", net.GetProperty("afterGap").GetString());
        Assert.Equal(["10.2.0", "10.2.1"], net.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("patch").GetProperty("id").GetString()));
    }

    [Fact]
    public async Task Net_state_drops_a_full_text_superseded_before_the_interval()
    {
        await SeedAsync();

        var net = await GetJsonAsync("/api/elements/perk/final-verdict/net?from=2026-11-01&to=2026-11-30");

        Assert.Equal(JsonValueKind.Null, net.GetProperty("before").ValueKind);
        Assert.Equal("outdated", net.GetProperty("beforeGap").GetString());
        Assert.Equal(JsonValueKind.Null, net.GetProperty("introducedIn").ValueKind);
        Assert.Equal(JsonValueKind.Null, net.GetProperty("after").ValueKind);
        Assert.Equal("outdated", net.GetProperty("afterGap").GetString());
    }

    [Fact]
    public async Task Net_state_after_is_the_last_text_up_to_the_end_even_when_published_before_the_interval()
    {
        // Cas de Trail of Torment (2024) : texte complet avant l'intervalle, dépassé par un changement partiel dedans.
        await SeedAsync();

        var net = await GetJsonAsync("/api/elements/perk/final-verdict/net?from=2026-10-07&to=2026-11-30");

        Assert.Equal("10.2.0", net.GetProperty("before").GetProperty("patch").GetProperty("id").GetString());
        Assert.Equal(JsonValueKind.Null, net.GetProperty("after").ValueKind);
        Assert.Equal("outdated", net.GetProperty("afterGap").GetString());
        Assert.Equal(["10.2.1"], net.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("patch").GetProperty("id").GetString()));
    }

    [Fact]
    public async Task Net_state_of_an_element_unchanged_in_the_interval_keeps_the_same_text_on_both_sides()
    {
        await SeedAsync();

        var net = await GetJsonAsync("/api/elements/perk/sprint-burst/net?from=2026-11-01&to=2026-11-30");

        Assert.Equal("10.2.1", net.GetProperty("before").GetProperty("patch").GetProperty("id").GetString());
        Assert.Equal("10.2.1", net.GetProperty("after").GetProperty("patch").GetProperty("id").GetString());
        Assert.Equal(["equal"], Ops(net.GetProperty("before")).Concat(Ops(net.GetProperty("after"))).Distinct());
        Assert.Equal(RecapDataset.SprintBurstThird, Concatenate(net.GetProperty("after")));
        Assert.Equal(0, net.GetProperty("steps").GetArrayLength());
    }

    [Theory]
    [InlineData("sprint-burst")]
    [InlineData("final-verdict")]
    [InlineData("quick-gambit")]
    public async Task Net_state_up_to_today_ends_on_the_current_state_of_the_card(string slug)
    {
        await SeedAsync();

        var card = await GetJsonAsync($"/api/elements/perk/{slug}");
        var net = await GetJsonAsync($"/api/elements/perk/{slug}/net?from=2026-11-01");

        var current = card.GetProperty("currentState");
        var after = net.GetProperty("after");
        Assert.Equal(current.ValueKind, after.ValueKind);
        if (current.ValueKind == JsonValueKind.Object)
        {
            Assert.Equal(current.GetProperty("patch").GetProperty("id").GetString(), after.GetProperty("patch").GetProperty("id").GetString());
            Assert.Equal(string.Join('\n', current.GetProperty("lines").EnumerateArray().Select(line => line.GetString())), Concatenate(after));
        }

        Assert.Equal(card.GetProperty("currentStateGap").GetRawText(), net.GetProperty("afterGap").GetRawText());
    }

    [Theory]
    [InlineData("/api/elements/perk/final-verdict/net?from=2026-09-20&to=2026-09-30&includePtb=true", "10.2.0-ptb")]
    [InlineData("/api/elements/perk/final-verdict/net?from=2026-09-20&to=2026-10-31&includePtb=true", "10.2.0-ptb")]
    [InlineData("/api/elements/killer/the-executioner/net?from=2026-09-20&to=2026-09-30&includePtb=true", "10.2.0-ptb")]
    [InlineData("/api/elements/perk/final-verdict/net?from=2026-09-20&to=2026-10-31", "10.2.0")]
    public async Task Net_state_with_ptb_dates_an_element_added_by_a_ptb_of_the_interval_from_that_ptb(string path, string introducedIn)
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            await RecapDataset.SeedPtbIntroductionAsync(database);
        }

        var net = await GetJsonAsync(path);

        Assert.Equal(JsonValueKind.Null, net.GetProperty("before").ValueKind);
        Assert.Equal("introduced", net.GetProperty("beforeGap").GetString());
        Assert.Equal(introducedIn, net.GetProperty("introducedIn").GetProperty("id").GetString());
    }

    [Theory]
    [InlineData("/api/elements/perk/final-verdict/net?from=2026-09-20&to=2026-09-30")]
    [InlineData("/api/elements/perk/quick-gambit/net?from=2026-09-20&to=2026-09-30&includePtb=true")]
    public async Task A_ptb_addition_does_not_introduce_without_ptb_nor_an_element_already_seen_live(string path)
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            await RecapDataset.SeedPtbIntroductionAsync(database);
        }

        var net = await GetJsonAsync(path);

        Assert.Equal("undocumented", net.GetProperty("beforeGap").GetString());
        Assert.Equal(JsonValueKind.Null, net.GetProperty("introducedIn").ValueKind);
    }

    /// <summary>
    /// Un ajout décidé sur le verbe de la ligne, hors titre « New … », ne date pas l'apparition d'un élément
    /// ancien, ni en live ni en PTB avec <c>includePtb</c> (Haddie Kaur en 6.6.0-ptb, The Ghost Face en 5.7.2) ;
    /// la date de premier rattachement de la fiche, elle, ne change pas.
    /// </summary>
    [Theory]
    [InlineData("/api/elements/killer/the-ghost-face/net?from=2026-09-01&to=2026-11-30")]
    [InlineData("/api/elements/survivor/haddie-kaur/net?from=2026-09-20&to=2026-09-30&includePtb=true")]
    [InlineData("/api/elements/survivor/haddie-kaur/net?fromVersion=10.2.0&toVersion=10.2.0")]
    [InlineData("/api/elements/perk/down-to-the-last/net?fromVersion=10.2.0&toVersion=10.2.0")]
    public async Task An_addition_outside_a_new_title_does_not_date_the_appearance_of_an_older_element(string path)
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            await RecapDataset.SeedLateAdditionsAsync(database);
        }

        var net = await GetJsonAsync(path);
        var card = await GetJsonAsync(path[..path.IndexOf("/net", StringComparison.Ordinal)]);

        Assert.Equal("undocumented", net.GetProperty("beforeGap").GetString());
        Assert.Equal(JsonValueKind.Null, net.GetProperty("introducedIn").ValueKind);
        Assert.NotEqual(0, net.GetProperty("steps").GetArrayLength());
        Assert.Equal(JsonValueKind.Object, card.GetProperty("firstSeen").ValueKind);
    }

    [Fact]
    public async Task Net_state_of_an_old_element_without_text_is_undocumented()
    {
        await SeedAsync();

        var net = await GetJsonAsync("/api/elements/perk/quick-gambit/net?from=2026-10-01&to=2026-11-30");

        Assert.Equal("undocumented", net.GetProperty("beforeGap").GetString());
        Assert.Equal("undocumented", net.GetProperty("afterGap").GetString());
        Assert.Equal(JsonValueKind.Null, net.GetProperty("introducedIn").ValueKind);
    }

    [Fact]
    public async Task Net_state_of_an_element_without_full_texts_keeps_its_steps()
    {
        await SeedAsync();

        var net = await GetJsonAsync("/api/elements/perk/quick-gambit/net?from=2026-09-01&to=2026-11-30");

        Assert.Equal(JsonValueKind.Null, net.GetProperty("before").ValueKind);
        Assert.Equal(JsonValueKind.Null, net.GetProperty("after").ValueKind);
        Assert.Equal(["10.1.0", "10.2.2"], net.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("patch").GetProperty("id").GetString()));
    }

    private static string Concatenate(JsonElement side) =>
        string.Concat(side.GetProperty("segments").EnumerateArray().Select(segment => segment.GetProperty("text").GetString()));

    private static string[] Ops(JsonElement side) =>
        [.. side.GetProperty("segments").EnumerateArray().Select(segment => segment.GetProperty("op").GetString()!)];

    private static string[] Texts(JsonElement side, string op) =>
        [.. side.GetProperty("segments").EnumerateArray()
            .Where(segment => segment.GetProperty("op").GetString() == op)
            .Select(segment => segment.GetProperty("text").GetString()!)];
}
