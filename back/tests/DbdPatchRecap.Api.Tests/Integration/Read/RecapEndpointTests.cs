using System.Net;
using System.Text.Json;
using DbdPatchRecap.Api.Common.Caching;
using DbdPatchRecap.Api.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;

namespace DbdPatchRecap.Api.Tests.Integration.Read;

public sealed class RecapEndpointTests(PostgresFixture fixture) : ReadApiTestBase(fixture)
{
    private const string WholePeriod = "/api/recap?from=2026-09-01&to=2026-11-30";

    [Theory]
    [InlineData("2026-10-05", true)]
    [InlineData("2026-10-06", true)]
    [InlineData("2026-10-07", false)]
    public async Task F1_the_start_bound_is_inclusive(string from, bool chapterIncluded)
    {
        await SeedAsync();

        var recap = await GetJsonAsync($"/api/recap?from={from}&to=2026-11-30");

        var patches = Strings(recap.GetProperty("patches"), "id");
        Assert.Equal(chapterIncluded, patches.Contains("10.2.0"));
        Assert.Contains("10.2.2", patches);
        Assert.DoesNotContain("10.1.0", patches);
    }

    [Theory]
    [InlineData("2026-10-19", false)]
    [InlineData("2026-10-20", true)]
    [InlineData("2026-10-21", true)]
    public async Task F1_the_end_bound_is_inclusive(string to, bool bugfixIncluded)
    {
        await SeedAsync();

        var recap = await GetJsonAsync($"/api/recap?from=2026-10-06&to={to}");

        var patches = Strings(recap.GetProperty("patches"), "id");
        Assert.Equal(bugfixIncluded, patches.Contains("10.2.1"));
        Assert.DoesNotContain("10.2.2", patches);
        Assert.Equal(patches.Length, recap.GetProperty("totals").GetProperty("patches").GetInt32());
    }

    [Fact]
    public async Task F1_versions_convert_to_their_live_dates_inclusively()
    {
        await SeedAsync();

        var recap = await GetJsonAsync("/api/recap?fromVersion=10.2.0&toVersion=10.2.1");

        Assert.Equal(["10.2.0", "10.2.1"], Strings(recap.GetProperty("patches"), "id"));
        var interval = recap.GetProperty("interval");
        Assert.Equal(RecapDataset.ChapterDate, interval.GetProperty("from").GetString());
        Assert.Equal(RecapDataset.BugfixDate, interval.GetProperty("to").GetString());
        Assert.Equal("10.2.0", interval.GetProperty("fromVersion").GetString());
        Assert.False(interval.GetProperty("toIsLatest").GetBoolean());
    }

    [Fact]
    public async Task F2_an_element_changed_three_times_gives_one_item_with_three_ordered_steps()
    {
        await SeedAsync();

        var recap = await GetJsonAsync(WholePeriod);

        var item = Assert.Single(recap.GetProperty("items").EnumerateArray(), item => item.GetProperty("key").GetString() == "perk:sprint-burst");
        Assert.Equal(["10.1.0", "10.2.0", "10.2.1"], item.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("patch").GetProperty("id").GetString()));
        Assert.All(item.GetProperty("steps").EnumerateArray(), step => Assert.Single(step.GetProperty("blocks").EnumerateArray()));
        Assert.Equal("perks", item.GetProperty("category").GetString());
        Assert.Equal("survivor", item.GetProperty("role").GetString());
        Assert.False(item.GetProperty("isNew").GetBoolean());
        Assert.Equal(["rework", "unclassified"], item.GetProperty("natures").EnumerateArray().Select(nature => nature.GetString()));
        var element = item.GetProperty("element");
        Assert.Equal("meg-thomas", element.GetProperty("owner").GetProperty("slug").GetString());
        Assert.Equal(JsonValueKind.Null, element.GetProperty("icon").ValueKind);
    }

    [Fact]
    public async Task Ptb_deltas_known_issues_and_ptb_to_live_notes_never_reach_the_recap()
    {
        await SeedAsync();

        var recap = await GetJsonAsync(WholePeriod);

        var roles = recap.GetProperty("items").EnumerateArray()
            .SelectMany(item => item.GetProperty("steps").EnumerateArray())
            .SelectMany(step => step.GetProperty("blocks").EnumerateArray())
            .Select(block => block.GetProperty("role").GetString())
            .Distinct();
        Assert.Equal(["change"], roles);
        var lines = recap.GetRawText();
        Assert.DoesNotContain("We've increased the Exhausted duration.", lines, StringComparison.Ordinal);
        Assert.DoesNotContain("(was 30 seconds)", lines, StringComparison.Ordinal);
        Assert.DoesNotContain("locker exit", lines, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Bugfixes_are_summarized_by_patch_without_their_blocks()
    {
        await SeedAsync();

        var recap = await GetJsonAsync(WholePeriod);

        var summaries = recap.GetProperty("bugfixes").EnumerateArray().ToList();
        Assert.Equal(["10.2.0", "10.2.1"], summaries.Select(summary => summary.GetProperty("patch").GetProperty("id").GetString()));
        Assert.Equal([1, 2], summaries.Select(summary => summary.GetProperty("count").GetInt32()));
        var topics = summaries[1].GetProperty("topics").EnumerateArray().Select(topic => (topic.GetProperty("key").GetString(), topic.GetProperty("count").GetInt32()));
        Assert.Equal([("killers", 1), ("perks", 1)], topics);
        Assert.All(summaries, summary => Assert.False(summary.TryGetProperty("blocks", out _)));
        Assert.DoesNotContain("could not mori", recap.GetRawText(), StringComparison.Ordinal);
        Assert.Equal(3, recap.GetProperty("totals").GetProperty("bugfixes").GetInt32());
    }

    [Fact]
    public async Task Each_bugfix_summary_matches_the_group_loaded_on_demand_block_by_block()
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            await RecapDataset.SeedKillerItemAsync(database);
        }

        var recap = await GetJsonAsync(WholePeriod);

        foreach (var summary in recap.GetProperty("bugfixes").EnumerateArray())
        {
            var id = summary.GetProperty("patch").GetProperty("id").GetString();
            var group = await GetJsonAsync($"/api/patches/{id}/bugfixes");
            Assert.Equal(id, group.GetProperty("patch").GetProperty("id").GetString());
            Assert.Equal(summary.GetProperty("count").GetInt32(), group.GetProperty("blocks").GetArrayLength());
            Assert.Equal(summary.GetProperty("topics").GetRawText(), group.GetProperty("topics").GetRawText());
            Assert.Equal(Keys(summary), [.. group.GetProperty("blocks").EnumerateArray().Select(KeysOf)]);
            Assert.Equal(
                [.. summary.GetProperty("categories").EnumerateArray().Select(category => category.GetString()!)],
                [.. group.GetProperty("blocks").EnumerateArray().Select(TopicOf)]);
        }
    }

    [Fact]
    public async Task Bugfix_summaries_list_the_keys_of_each_block_path_then_mentions_with_their_owners()
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            await RecapDataset.SeedKillerItemAsync(database);
        }

        var recap = await GetJsonAsync(WholePeriod);

        var summaries = recap.GetProperty("bugfixes").EnumerateArray().ToList();
        Assert.Equal([["perk:sprint-burst", "survivor:meg-thomas"]], Keys(summaries[0]));
        Assert.Equal(
            [["killer:the-executioner"], ["perk:final-verdict", "killer:the-executioner"], ["killer:the-executioner", "perk:final-verdict"]],
            Keys(summaries[1]));
        Assert.All(summaries, summary =>
        {
            Assert.Equal(summary.GetProperty("count").GetInt32(), summary.GetProperty("keys").GetArrayLength());
            Assert.Equal(summary.GetProperty("count").GetInt32(), summary.GetProperty("categories").GetArrayLength());
        });
    }

    [Theory]
    [InlineData("/api/recap?from=2022-01-01&to=2022-12-31")]
    [InlineData(WholePeriod)]
    public async Task Bugfix_summaries_match_the_patch_counts(string path)
    {
        await SeedAsync();

        var recap = await GetJsonAsync(path);

        var bugfixCounts = recap.GetProperty("patches").EnumerateArray()
            .Where(patch => patch.GetProperty("bugfixCount").GetInt32() > 0)
            .Select(patch => (patch.GetProperty("id").GetString(), patch.GetProperty("bugfixCount").GetInt32()));
        var summaries = recap.GetProperty("bugfixes").EnumerateArray().ToList();
        Assert.Equal(bugfixCounts, summaries.Select(summary => (summary.GetProperty("patch").GetProperty("id").GetString(), summary.GetProperty("count").GetInt32())));
        Assert.Equal(summaries.Sum(summary => summary.GetProperty("count").GetInt32()), recap.GetProperty("totals").GetProperty("bugfixes").GetInt32());
    }

    [Fact]
    public async Task A_bugfix_without_element_counts_without_element_nor_facet()
    {
        await SeedAsync();

        var recap = await GetJsonAsync("/api/recap?from=2022-01-01&to=2022-12-31");

        var floor = Assert.Single(recap.GetProperty("bugfixes").EnumerateArray());
        Assert.Equal(1, floor.GetProperty("count").GetInt32());
        Assert.Equal([[]], Keys(floor));
        Assert.Equal(0, recap.GetProperty("facets").GetArrayLength());
    }

    [Fact]
    public async Task Facets_list_filterable_elements_and_their_owners_by_kind_then_name()
    {
        await SeedAsync();

        var recap = await GetJsonAsync(WholePeriod);

        Assert.Equal(
            [
                ("killer:the-executioner", 3, 2),
                ("survivor:meg-thomas", 3, 1),
                ("perk:final-verdict", 2, 1),
                ("perk:quick-gambit", 2, 0),
                ("perk:sprint-burst", 3, 1),
            ],
            Facets(recap));
        var owner = recap.GetProperty("facets")[1].GetProperty("element");
        Assert.Equal("Meg Thomas", owner.GetProperty("name").GetString());
        Assert.Equal("survivor", owner.GetProperty("role").GetString());
        Assert.Equal(JsonValueKind.Null, owner.GetProperty("owner").ValueKind);
    }

    [Theory]
    [InlineData(WholePeriod)]
    [InlineData(WholePeriod + "&includePtb=true")]
    [InlineData("/api/recap?from=2026-10-07&to=2026-11-30")]
    public async Task Every_facet_counts_what_the_front_filter_on_its_key_keeps(string path)
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            await RecapDataset.SeedKillerItemAsync(database);
            await RecapDataset.SeedMentionOnlyChangeAsync(database);
            await RecapDataset.SeedExampleCitationAsync(database);
            await RecapDataset.SeedLateAdditionsAsync(database);
        }

        var recap = await GetJsonAsync(path);

        var facets = Facets(recap);
        Assert.NotEmpty(facets);
        AssertHeaderTotalsMatchTheGallery(recap);
        var allItems = recap.GetProperty("items").EnumerateArray().ToList();
        var blockKeys = recap.GetProperty("bugfixes").EnumerateArray().SelectMany(Keys).ToList();
        Assert.All(facets, facet =>
        {
            var changes = allItems
                .Where(item => FilterKeeps(item, facet.Key))
                .Sum(item => item.GetProperty("steps").EnumerateArray().Sum(step => step.GetProperty("blocks").GetArrayLength()));
            Assert.Equal(changes, facet.Changes);
            Assert.Equal(blockKeys.Count(keys => keys.Contains(facet.Key)), facet.Bugfixes);
            Assert.True(facet.Changes + facet.Bugfixes > 0);
        });
        var items = allItems.Where(item => item.GetProperty("element").ValueKind == JsonValueKind.Object).ToList();
        var cited = items.Select(item => item.GetProperty("element"))
            .SelectMany(element => new[] { element, element.GetProperty("owner") })
            .Where(element => element.ValueKind == JsonValueKind.Object)
            .Select(element => element.GetProperty("key").GetString()!)
            .Where(key => !key.StartsWith("system:", StringComparison.Ordinal));
        Assert.Subset(facets.Select(facet => facet.Key).ToHashSet(), cited.ToHashSet());
    }

    /// <summary>
    /// Constat CF2 : une perk citée en exemple par un changement d'interface sans élément (« e.g. Corrupt
    /// Intervention ») a une facette ; l'en-tête la compte aussi, et le filtre la retient sous sa perk.
    /// </summary>
    [Fact]
    public async Task A_perk_only_cited_as_an_example_is_touched_in_the_header_as_in_the_gallery()
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            await RecapDataset.SeedExampleCitationAsync(database);
        }

        var recap = await GetJsonAsync("/api/recap?fromVersion=10.2.2&toVersion=10.2.2");

        Assert.Equal(["perk:quick-gambit"], Strings(recap.GetProperty("items"), "key").Where(key => key.StartsWith("perk:", StringComparison.Ordinal)));
        Assert.Contains(("perk:sprint-burst", 1, 0), Facets(recap));
        Assert.Equal(2, recap.GetProperty("totals").GetProperty("perks").GetInt32());
        AssertHeaderTotalsMatchTheGallery(recap);
    }

    [Fact]
    public async Task A_change_without_element_counts_in_the_facets_of_its_mentions_and_their_owners()
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            await RecapDataset.SeedMentionOnlyChangeAsync(database);
        }

        var recap = await GetJsonAsync(WholePeriod);

        var item = recap.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("steps")[0].GetProperty("blocks")[0].GetProperty("lines")[0].GetProperty("text").GetString() == RecapDataset.MentionOnlyLine);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("element").ValueKind);
        var facets = Facets(recap);
        Assert.Contains(("killer:the-executioner", 4, 2), facets);
        Assert.Contains(("perk:final-verdict", 3, 1), facets);
    }

    [Fact]
    public async Task An_item_owned_by_a_killer_is_listed_with_the_killers_and_as_a_facet()
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            await RecapDataset.SeedKillerItemAsync(database);
        }

        var recap = await GetJsonAsync(WholePeriod);

        var item = recap.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("key").GetString() == "item:verdict-scroll");
        Assert.Equal("killers", item.GetProperty("category").GetString());
        Assert.Equal(["killers"], item.GetProperty("categories").EnumerateArray().Select(category => category.GetString()));
        var facets = Facets(recap);
        Assert.Equal(("item:verdict-scroll", 1, 0), facets[^1]);
        Assert.Equal(("killer:the-executioner", 4, 3), facets[0]);
    }

    [Fact]
    public async Task Including_ptb_adds_the_ptb_step_in_date_order()
    {
        await SeedAsync();

        var recap = await GetJsonAsync(WholePeriod + "&includePtb=true");

        Assert.Contains("10.2.0-ptb", Strings(recap.GetProperty("patches"), "id"));
        var item = recap.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("key").GetString() == "perk:sprint-burst");
        Assert.Equal(["10.1.0", "10.2.0-ptb", "10.2.0", "10.2.1"], item.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("patch").GetProperty("id").GetString()));
    }

    [Fact]
    public async Task Elements_that_appear_in_the_interval_are_new_content_once()
    {
        await SeedAsync();

        var whole = await GetJsonAsync(WholePeriod);
        var afterChapter = await GetJsonAsync("/api/recap?from=2026-10-07&to=2026-11-30");

        var verdict = whole.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("key").GetString() == "perk:final-verdict");
        Assert.True(verdict.GetProperty("isNew").GetBoolean());
        Assert.Equal("new-content", verdict.GetProperty("category").GetString());
        Assert.Equal("killer", verdict.GetProperty("role").GetString());
        Assert.Equal(2, verdict.GetProperty("steps").GetArrayLength());
        Assert.Equal("new-content", whole.GetProperty("items")[0].GetProperty("category").GetString());

        var republished = afterChapter.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("key").GetString() == "perk:final-verdict");
        Assert.False(republished.GetProperty("isNew").GetBoolean());
        Assert.Equal("perks", republished.GetProperty("category").GetString());
        Assert.Equal(["perks"], republished.GetProperty("categories").EnumerateArray().Select(category => category.GetString()));
    }

    /// <summary>
    /// Constats NOUVEAUTE-MENTION-SINGLE et NOUVEAUTE-AJOUT-ELEMENT-ANCIEN : un ajout décidé sur le verbe de la
    /// ligne, hors titre « New … », ne fait pas apparaître l'élément qu'il touche, même à son premier
    /// rattachement (The Ghost Face en 5.7.2, Haddie Kaur en 6.6.0 et 6.6.0 PTB, Down to the Last en 6.1.0).
    /// </summary>
    [Theory]
    [InlineData(WholePeriod)]
    [InlineData(WholePeriod + "&includePtb=true")]
    public async Task An_addition_outside_a_new_title_never_makes_an_older_element_new(string path)
    {
        await SeedAsync();
        await using (var database = CreateDbContext())
        {
            await RecapDataset.SeedLateAdditionsAsync(database);
        }

        var recap = await GetJsonAsync(path);

        Assert.Equal(["killer:the-executioner", "perk:final-verdict"], Strings(recap.GetProperty("newElements"), "key"));
        var items = recap.GetProperty("items").EnumerateArray().ToDictionary(item => item.GetProperty("key").GetString()!);
        Assert.All(
            new[] { ("killer:the-ghost-face", "killers"), ("survivor:haddie-kaur", "survivors"), ("perk:down-to-the-last", "perks") },
            expected =>
            {
                var item = items[expected.Item1];
                Assert.False(item.GetProperty("isNew").GetBoolean());
                Assert.Equal(expected.Item2, item.GetProperty("category").GetString());
                Assert.DoesNotContain("new-content", item.GetProperty("categories").EnumerateArray().Select(category => category.GetString()));
            });
        var newContent = recap.GetProperty("patches").EnumerateArray().ToDictionary(
            patch => patch.GetProperty("id").GetString()!,
            patch => patch.GetProperty("newContent").EnumerateArray().Select(entry => (entry.GetProperty("kind").GetString(), entry.GetProperty("count").GetInt32())).ToList());
        Assert.Empty(newContent["10.1.0"]);
        Assert.Equal([("killer", 1), ("perk", 1)], newContent["10.2.0"]);
        if (newContent.TryGetValue("10.2.0-ptb", out var ptb))
        {
            Assert.Empty(ptb);
        }
    }

    [Fact]
    public async Task New_elements_are_listed_in_order_of_appearance_and_only_once()
    {
        await SeedAsync();

        var whole = await GetJsonAsync(WholePeriod);
        var afterChapter = await GetJsonAsync("/api/recap?from=2026-10-07&to=2026-11-30");

        Assert.Equal(["killer:the-executioner", "perk:final-verdict"], Strings(whole.GetProperty("newElements"), "key"));
        Assert.Equal(0, afterChapter.GetProperty("newElements").GetArrayLength());
    }

    [Fact]
    public async Task Every_item_is_new_content_exactly_when_new_and_lists_its_own_category()
    {
        await SeedAsync();

        var recap = await GetJsonAsync(WholePeriod + "&includePtb=true");

        Assert.All(recap.GetProperty("items").EnumerateArray(), item =>
        {
            var category = item.GetProperty("category").GetString();
            var categories = item.GetProperty("categories").EnumerateArray().Select(value => value.GetString()).ToList();
            Assert.Equal(item.GetProperty("isNew").GetBoolean(), category == "new-content");
            Assert.Equal(item.GetProperty("isNew").GetBoolean(), categories.Contains("new-content"));
            Assert.Contains(category, categories);
        });
        var verdict = recap.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("key").GetString() == "perk:final-verdict");
        Assert.Equal(["new-content", "perks"], verdict.GetProperty("categories").EnumerateArray().Select(value => value.GetString()));
    }

    [Fact]
    public async Task Intervals_that_cover_the_same_patches_share_one_cached_content()
    {
        await SeedAsync();

        await GetJsonAsync(WholePeriod);
        await GetJsonAsync("/api/recap?from=2026-08-15&to=2026-12-01");
        await GetJsonAsync("/api/recap?fromVersion=10.1.0&toVersion=10.2.2");

        Assert.Equal(1, Fixture.Factory.Services.GetRequiredService<ReadCache>().Count);
    }

    [Fact]
    public async Task A_change_without_element_is_its_own_item_with_the_section_role()
    {
        await SeedAsync();

        var recap = await GetJsonAsync(WholePeriod);

        var item = recap.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("element").ValueKind == JsonValueKind.Null);
        Assert.StartsWith("block:", item.GetProperty("key").GetString(), StringComparison.Ordinal);
        Assert.Equal("systems", item.GetProperty("category").GetString());
        Assert.Equal("killer", item.GetProperty("role").GetString());
        var block = item.GetProperty("steps")[0].GetProperty("blocks")[0];
        Assert.Equal(RecapDataset.GeneratorLine, block.GetProperty("lines")[0].GetProperty("text").GetString());
        var source = block.GetProperty("source");
        Assert.Equal(["Gameplay", "Killer Updates"], source.GetProperty("sectionPath").EnumerateArray().Select(label => label.GetString()));
        Assert.Equal("steam", source.GetProperty("source").GetString());
        Assert.True(source.GetProperty("online").GetBoolean());
        Assert.Equal(source.GetProperty("noteId").GetString() + "-4", block.GetProperty("id").GetString());
    }

    [Fact]
    public async Task Items_follow_the_category_order_then_the_name_and_totals_match()
    {
        await SeedAsync();

        var recap = await GetJsonAsync(WholePeriod);

        var keys = Strings(recap.GetProperty("items"), "key");
        Assert.Equal(["perk:final-verdict", "killer:the-executioner", "perk:quick-gambit", "perk:sprint-burst"], keys[..4]);
        Assert.StartsWith("block:", keys[4], StringComparison.Ordinal);
        var totals = recap.GetProperty("totals");
        Assert.Equal(4, totals.GetProperty("patches").GetInt32());
        Assert.Equal(9, totals.GetProperty("changes").GetInt32());
        Assert.Equal(4, totals.GetProperty("elements").GetInt32());
        Assert.Equal(3, totals.GetProperty("perks").GetInt32());
    }

    [Fact]
    public async Task Coverage_flags_an_interval_that_starts_before_the_floor()
    {
        await SeedAsync();

        var before = await GetJsonAsync("/api/recap?from=2022-01-01&to=2022-12-31");
        var after = await GetJsonAsync(WholePeriod);

        var coverage = before.GetProperty("coverage");
        Assert.Equal("6.0.1", coverage.GetProperty("floorVersion").GetString());
        Assert.Equal(RecapDataset.FloorDate, coverage.GetProperty("floorDate").GetString());
        Assert.Equal(["9.3.1"], coverage.GetProperty("gaps").EnumerateArray().Select(gap => gap.GetString()));
        Assert.True(coverage.GetProperty("startsBeforeFloor").GetBoolean());
        Assert.False(after.GetProperty("coverage").GetProperty("startsBeforeFloor").GetBoolean());
    }

    [Fact]
    public async Task An_empty_interval_is_a_valid_empty_recap()
    {
        await SeedAsync();

        var recap = await GetJsonAsync("/api/recap?from=2025-01-01&to=2025-01-31");

        Assert.Equal(0, recap.GetProperty("items").GetArrayLength());
        Assert.Equal(0, recap.GetProperty("facets").GetArrayLength());
        Assert.Equal(0, recap.GetProperty("bugfixes").GetArrayLength());
        Assert.Equal(0, recap.GetProperty("totals").GetProperty("patches").GetInt32());
    }

    [Theory]
    [InlineData("/api/recap", "invalid-interval")]
    [InlineData("/api/recap?to=2026-10-01", "invalid-interval")]
    [InlineData("/api/recap?from=2026-10-01&fromVersion=10.2.0", "invalid-interval")]
    [InlineData("/api/recap?from=2026-11-01&to=2026-10-01", "invalid-interval")]
    [InlineData("/api/recap?from=01-10-2026", "invalid-interval")]
    [InlineData("/api/recap?from=2026-10-01&from=2026-10-02", "invalid-interval")]
    [InlineData("/api/recap?fromVersion=9.9.9", "unknown-version")]
    [InlineData("/api/recap?fromVersion=banana", "unknown-version")]
    [InlineData("/api/recap?fromVersion=10.2.0&toVersion=10.4.0", "unknown-version")]
    [InlineData("/api/recap?from=2026-10-01&includePtb=maybe", "invalid-query")]
    public async Task Invalid_intervals_answer_a_problem_with_the_contract_code(string path, string code)
    {
        await SeedAsync();

        var problem = await GetProblemAsync(path, HttpStatusCode.BadRequest);

        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
    }

    /// <summary>
    /// Chaque nombre de l'en-tête du récap (patchs, changements, perks touchées) égale ce que l'écran montre
    /// ailleurs : patchs listés, blocs des items, facettes perk à changements (rangée de la galerie).
    /// </summary>
    private static void AssertHeaderTotalsMatchTheGallery(JsonElement recap)
    {
        var totals = recap.GetProperty("totals");
        var items = recap.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(recap.GetProperty("patches").GetArrayLength(), totals.GetProperty("patches").GetInt32());
        Assert.Equal(
            items.Sum(item => item.GetProperty("steps").EnumerateArray().Sum(step => step.GetProperty("blocks").GetArrayLength())),
            totals.GetProperty("changes").GetInt32());
        Assert.Equal(
            Facets(recap).Count(facet => facet.Key.StartsWith("perk:", StringComparison.Ordinal) && facet.Changes > 0),
            totals.GetProperty("perks").GetInt32());
        Assert.Equal(
            recap.GetProperty("bugfixes").EnumerateArray().Sum(summary => summary.GetProperty("count").GetInt32()),
            totals.GetProperty("bugfixes").GetInt32());
    }

    private static List<(string Key, int Changes, int Bugfixes)> Facets(JsonElement recap) =>
        [.. recap.GetProperty("facets").EnumerateArray().Select(facet => (
            facet.GetProperty("element").GetProperty("key").GetString()!,
            facet.GetProperty("changes").GetInt32(),
            facet.GetProperty("bugfixes").GetInt32()))];

    private static List<string[]> Keys(JsonElement summary) =>
        [.. summary.GetProperty("keys").EnumerateArray().Select(keys => keys.EnumerateArray().Select(key => key.GetString()!).ToArray())];

    /// <summary>
    /// Clés d'un bloc servi, calculées comme le front (docs/api.md, <c>BugfixSummary.keys</c>) : chemin puis
    /// mentions, chaque élément suivi de son propriétaire, sans doublon, ordre de première apparition.
    /// </summary>
    private static string[] KeysOf(JsonElement block) =>
        [.. KeysOf(block.GetProperty("elementPath").EnumerateArray().Concat(block.GetProperty("mentions").EnumerateArray()))];

    private static IEnumerable<string> KeysOf(IEnumerable<JsonElement> elements) =>
        elements
            .SelectMany(element => new[] { element.GetProperty("key"), element.GetProperty("owner") is { ValueKind: JsonValueKind.Object } owner ? owner.GetProperty("key") : default })
            .Where(key => key.ValueKind == JsonValueKind.String)
            .Select(key => key.GetString()!)
            .Distinct();

    /// <summary>Thème d'un bloc servi, comme le front le juge : <c>topic</c>, à défaut <c>category</c>.</summary>
    private static string TopicOf(JsonElement block) =>
        (block.TryGetProperty("topic", out var topic) && topic.ValueKind == JsonValueKind.String ? topic : block.GetProperty("category")).GetString()!;

    /// <summary>Filtre d'élément du front : l'élément de l'item ou son propriétaire ; sans élément, ses mentions et leurs propriétaires.</summary>
    private static bool FilterKeeps(JsonElement item, string key) =>
        item.GetProperty("element") is { ValueKind: JsonValueKind.Object } element
            ? KeysOf([element]).Contains(key)
            : KeysOf(item.GetProperty("steps")[0].GetProperty("blocks")[0].GetProperty("mentions").EnumerateArray()).Contains(key);
}
