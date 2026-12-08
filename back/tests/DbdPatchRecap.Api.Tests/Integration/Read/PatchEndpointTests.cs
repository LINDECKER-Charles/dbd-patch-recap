using System.Net;
using System.Text.Json;
using DbdPatchRecap.Api.Tests.Fixtures;

namespace DbdPatchRecap.Api.Tests.Integration.Read;

public sealed class PatchEndpointTests(PostgresFixture fixture) : ReadApiTestBase(fixture)
{
    [Fact]
    public async Task Patches_are_listed_newest_first_without_ptb_by_default()
    {
        await SeedAsync();

        var live = await GetJsonAsync("/api/patches");
        var all = await GetJsonAsync("/api/patches?includePtb=true");

        Assert.Equal(["10.2.2", "10.2.1", "10.2.0", "10.1.0", "6.0.1"], Strings(live.GetProperty("patches"), "id"));
        Assert.Equal(["10.2.2", "10.2.1", "10.2.0", "10.2.0-ptb", "10.1.0", "6.0.1"], Strings(all.GetProperty("patches"), "id"));
    }

    [Fact]
    public async Task A_chapter_summary_counts_its_changes_and_new_content()
    {
        await SeedAsync();

        var all = await GetJsonAsync("/api/patches?includePtb=true");

        var chapter = all.GetProperty("patches").EnumerateArray().Single(patch => patch.GetProperty("id").GetString() == "10.2.0");
        Assert.Equal("chapter", chapter.GetProperty("type").GetString());
        Assert.Equal("Ashen Requiem", chapter.GetProperty("name").GetString());
        Assert.Equal(RecapDataset.ChapterDate, chapter.GetProperty("date").GetString());
        Assert.Equal("46", chapter.GetProperty("chapterNumber").GetString());
        Assert.Equal(4, chapter.GetProperty("changeCount").GetInt32());
        Assert.Equal(1, chapter.GetProperty("bugfixCount").GetInt32());
        Assert.Equal([("perks", 2), ("killers", 1), ("systems", 1)], Counts(chapter.GetProperty("categories"), "key"));
        Assert.Equal([("killer", 1), ("perk", 1)], Counts(chapter.GetProperty("newContent"), "kind"));
        Assert.Equal(JsonValueKind.Null, chapter.GetProperty("keyart").ValueKind);
        Assert.Equal("10.2.0-ptb", chapter.GetProperty("relatedPtbId").GetString());
        Assert.Equal(JsonValueKind.Null, chapter.GetProperty("relatedLiveId").ValueKind);

        var ptb = all.GetProperty("patches").EnumerateArray().Single(patch => patch.GetProperty("id").GetString() == "10.2.0-ptb");
        Assert.Equal("10.2.0", ptb.GetProperty("relatedLiveId").GetString());
        Assert.Equal(0, ptb.GetProperty("newContent").GetArrayLength());

        var bugfix = all.GetProperty("patches").EnumerateArray().Single(patch => patch.GetProperty("id").GetString() == "10.2.1");
        Assert.Equal(0, bugfix.GetProperty("newContent").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, bugfix.GetProperty("chapterNumber").ValueKind);
    }

    [Fact]
    public async Task The_patch_detail_gives_notes_neighbours_and_sections_in_note_order()
    {
        await SeedAsync();

        var detail = await GetJsonAsync("/api/patches/10.2.0");

        Assert.Equal("10.2.0", detail.GetProperty("patch").GetProperty("id").GetString());
        Assert.Equal(["main", "ptb-to-live"], Strings(detail.GetProperty("notes"), "kind"));
        Assert.Equal("10.1.0", detail.GetProperty("previous").GetProperty("id").GetString());
        Assert.Equal("10.2.1", detail.GetProperty("next").GetProperty("id").GetString());

        var sections = detail.GetProperty("sections").EnumerateArray().ToList();
        Assert.Equal(
            ["change", "change", "change", "change", "ptb-delta", "bugfix", "known-issue", "change"],
            sections.Select(section => section.GetProperty("role").GetString()));
        Assert.Equal(["Content", "New Killer: The Executioner"], sections[0].GetProperty("path").EnumerateArray().Select(label => label.GetString()));
        Assert.Equal("new-content", sections[0].GetProperty("category").GetString());
        Assert.Equal(0, sections[^1].GetProperty("path").GetArrayLength());
        Assert.All(sections, section => Assert.NotEqual(0, section.GetProperty("blocks").GetArrayLength()));
    }

    [Fact]
    public async Task The_first_patch_of_a_channel_has_no_previous_one()
    {
        await SeedAsync();

        var ptb = await GetJsonAsync("/api/patches/10.2.0-ptb");

        Assert.Equal(JsonValueKind.Null, ptb.GetProperty("previous").ValueKind);
        Assert.Equal(JsonValueKind.Null, ptb.GetProperty("next").ValueKind);
        Assert.Equal("10.2.0", ptb.GetProperty("patch").GetProperty("relatedLiveId").GetString());
    }

    [Theory]
    [InlineData("/api/patches/99.0.0")]
    [InlineData("/api/patches/99.0.0/bugfixes")]
    public async Task An_unknown_patch_is_not_found(string path)
    {
        await SeedAsync();

        var problem = await GetProblemAsync(path, HttpStatusCode.NotFound);

        Assert.Equal("not-found", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_bugfixes_of_a_patch_load_on_demand_in_note_order()
    {
        await SeedAsync();

        var group = await GetJsonAsync("/api/patches/10.2.1/bugfixes");

        Assert.Equal("10.2.1", group.GetProperty("patch").GetProperty("id").GetString());
        Assert.Equal([("killers", 1), ("perks", 1)], Counts(group.GetProperty("topics"), "key"));
        var blocks = group.GetProperty("blocks").EnumerateArray().ToList();
        Assert.Equal(["bugfix", "bugfix"], blocks.Select(block => block.GetProperty("role").GetString()));
        Assert.Equal(
            ["Fixed an issue where The Executioner could not mori.", "Fixed an issue with Final Verdict auras."],
            blocks.Select(block => block.GetProperty("lines")[0].GetProperty("text").GetString()));
        Assert.Equal("final-verdict", blocks[1].GetProperty("mentions")[0].GetProperty("slug").GetString());
    }

    [Theory]
    [InlineData("10.2.2")]
    [InlineData("10.2.0-PTB")]
    public async Task A_patch_without_bugfixes_has_an_empty_group(string id)
    {
        await SeedAsync();

        var group = await GetJsonAsync($"/api/patches/{id}/bugfixes");

        Assert.Equal(0, group.GetProperty("blocks").GetArrayLength());
        Assert.Equal(0, group.GetProperty("topics").GetArrayLength());
    }

    private static (string, int)[] Counts(JsonElement array, string keyProperty) =>
        [.. array.EnumerateArray().Select(item => (item.GetProperty(keyProperty).GetString()!, item.GetProperty("count").GetInt32()))];
}
