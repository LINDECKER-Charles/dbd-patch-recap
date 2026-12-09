using System.Net;
using System.Text.Json;
using DbdPatchRecap.Api.Tests.Fixtures;

namespace DbdPatchRecap.Api.Tests.Integration.Read;

public sealed class SearchEndpointTests(PostgresFixture fixture) : ReadApiTestBase(fixture)
{
    [Fact]
    public async Task F7_a_former_perk_name_puts_its_card_first()
    {
        await SeedAsync();

        var result = await GetJsonAsync("/api/search?q=bitter%20gambit");

        var elements = result.GetProperty("elements").EnumerateArray().ToList();
        Assert.Equal("perk:quick-gambit", elements[0].GetProperty("element").GetProperty("key").GetString());
        Assert.Equal("alias", elements[0].GetProperty("match").GetString());
        Assert.Equal("Bitter Gambit", elements[0].GetProperty("matchedAlias").GetString());
        Assert.Equal(2, elements[0].GetProperty("changeCount").GetInt32());
        Assert.Equal("item:bitter-gambit-charm", elements[1].GetProperty("element").GetProperty("key").GetString());
        Assert.Equal("name", elements[1].GetProperty("match").GetString());
        Assert.Equal(JsonValueKind.Null, elements[1].GetProperty("matchedAlias").ValueKind);
    }

    [Theory]
    [InlineData("Sprint Burst")]
    [InlineData("sprint bürst")]
    [InlineData("SPRINT-BURST")]
    [InlineData("sprnt burst")]
    public async Task F7_a_current_perk_name_is_found_first_ignoring_case_accents_and_typos(string query)
    {
        await SeedAsync();

        var result = await GetJsonAsync($"/api/search?q={Uri.EscapeDataString(query)}");

        var first = result.GetProperty("elements")[0];
        Assert.Equal("perk:sprint-burst", first.GetProperty("element").GetProperty("key").GetString());
        Assert.Equal("name", first.GetProperty("match").GetString());
        Assert.Equal(4, first.GetProperty("changeCount").GetInt32());
    }

    [Theory]
    [InlineData("Course effrénée")]
    [InlineData("course effrenee")]
    [InlineData("effre")]
    public async Task A_french_name_finds_its_element_and_is_reported_as_such(string query)
    {
        await SeedAsync();

        var result = await GetJsonAsync($"/api/search?q={Uri.EscapeDataString(query)}");

        var first = result.GetProperty("elements")[0];
        Assert.Equal("perk:sprint-burst", first.GetProperty("element").GetProperty("key").GetString());
        Assert.Equal("french-name", first.GetProperty("match").GetString());
        Assert.Equal(RecapDataset.SprintBurstFrench, first.GetProperty("matchedAlias").GetString());
    }

    [Fact]
    public async Task The_children_of_a_matching_owner_follow_it()
    {
        await SeedAsync();

        var result = await GetJsonAsync("/api/search?q=meg");

        var elements = result.GetProperty("elements").EnumerateArray().ToList();
        Assert.Equal(("survivor:meg-thomas", "name"), (elements[0].GetProperty("element").GetProperty("key").GetString(), elements[0].GetProperty("match").GetString()));
        Assert.Equal(("perk:sprint-burst", "owner"), (elements[1].GetProperty("element").GetProperty("key").GetString(), elements[1].GetProperty("match").GetString()));
    }

    [Fact]
    public async Task Change_text_is_searched_in_full_text_with_a_plain_snippet_and_highlights()
    {
        await SeedAsync();

        var result = await GetJsonAsync("/api/search?q=regress");

        var change = Assert.Single(result.GetProperty("changes").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, change.GetProperty("element").ValueKind);
        var snippet = change.GetProperty("snippet").GetString()!;
        // ts_headline coupe le fragment sur les mots : la ponctuation finale peut tomber.
        Assert.StartsWith("Generators now regress 10% faster when kicked by the Killer", snippet, StringComparison.Ordinal);
        var highlight = Assert.Single(change.GetProperty("highlights").EnumerateArray());
        Assert.Equal("regress", snippet.Substring(highlight[0].GetInt32(), highlight[1].GetInt32()));
        Assert.Equal("change", change.GetProperty("block").GetProperty("role").GetString());
    }

    [Fact]
    public async Task Full_text_matches_carry_their_element_and_skip_known_issues()
    {
        await SeedAsync();

        var result = await GetJsonAsync("/api/search?q=locker");
        var exhausted = await GetJsonAsync("/api/search?q=exhausted%20status");

        Assert.Equal(0, result.GetProperty("changes").GetArrayLength());
        var changes = exhausted.GetProperty("changes").EnumerateArray().ToList();
        Assert.NotEmpty(changes);
        Assert.All(changes, change => Assert.Equal("perk:sprint-burst", change.GetProperty("element").GetProperty("key").GetString()));
    }

    [Fact]
    public async Task N6_the_snippet_skips_a_heading_that_only_repeats_the_element_name()
    {
        await SeedAsync();

        var result = await GetJsonAsync("/api/search?q=exhausted%20status");

        var changes = result.GetProperty("changes").EnumerateArray().ToList();
        Assert.NotEmpty(changes);
        Assert.All(changes, change =>
        {
            var snippet = change.GetProperty("snippet").GetString()!;
            Assert.DoesNotContain("Sprint Burst", snippet, StringComparison.Ordinal);
            Assert.Contains("Exhausted status", snippet, StringComparison.Ordinal);
            Assert.All(change.GetProperty("highlights").EnumerateArray(), range =>
                Assert.Contains(snippet.Substring(range[0].GetInt32(), range[1].GetInt32()), new[] { "Exhausted", "status" }));
        });
    }

    [Fact]
    public async Task A_query_of_one_hundred_characters_outside_the_basic_plane_is_accepted()
    {
        await SeedAsync();

        var result = await GetJsonAsync("/api/search?q=" + Uri.EscapeDataString(new string('x', 99) + "🎃"));

        Assert.Equal(0, result.GetProperty("changes").GetArrayLength());
    }

    [Fact]
    public async Task Patches_are_found_by_version_prefix_or_name()
    {
        await SeedAsync();

        var byVersion = await GetJsonAsync("/api/search?q=10.2");
        var byName = await GetJsonAsync("/api/search?q=ashen");

        Assert.Equal(["10.2.2", "10.2.1", "10.2.0", "10.2.0-ptb"], Strings(byVersion.GetProperty("patches"), "id"));
        Assert.Equal(["10.2.0", "10.2.0-ptb"], Strings(byName.GetProperty("patches"), "id"));
        Assert.Equal("ashen", byName.GetProperty("query").GetString());
    }

    [Fact]
    public async Task The_query_is_trimmed_before_its_rules_and_echoed_trimmed()
    {
        await SeedAsync();

        var result = await GetJsonAsync("/api/search?q=%20%20ashen%09");

        Assert.Equal("ashen", result.GetProperty("query").GetString());
        Assert.Equal(["10.2.0", "10.2.0-ptb"], Strings(result.GetProperty("patches"), "id"));
    }

    [Fact]
    public async Task The_limit_bounds_each_list()
    {
        await SeedAsync();

        var result = await GetJsonAsync("/api/search?q=10.2&limit=2");

        Assert.Equal(2, result.GetProperty("patches").GetArrayLength());
    }

    [Theory]
    [InlineData("/api/search")]
    [InlineData("/api/search?q=a")]
    [InlineData("/api/search?q=%20a%20")]
    [InlineData("/api/search?q=%20%20%20")]
    [InlineData("/api/search?q=sprint&limit=0")]
    [InlineData("/api/search?q=sprint&limit=51")]
    [InlineData("/api/search?q=sprint&limit=ten")]
    [InlineData("/api/search?q=ab%00")]
    [InlineData("/api/search?q=a%00b")]
    [InlineData("/api/search?q=%F0%9F%8E%83")]
    public async Task Invalid_queries_answer_a_problem(string path)
    {
        var problem = await GetProblemAsync(path, HttpStatusCode.BadRequest);

        Assert.Equal("invalid-query", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_query_longer_than_100_characters_is_rejected()
    {
        var problem = await GetProblemAsync("/api/search?q=" + new string('a', 101), HttpStatusCode.BadRequest);

        Assert.Equal("invalid-query", problem.GetProperty("code").GetString());
    }
}
