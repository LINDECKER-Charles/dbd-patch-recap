using DbdPatchRecap.Domain.Versions;

namespace DbdPatchRecap.Ingestion.Tests.Domain;

public sealed class GameVersionTests
{
    [Theory]
    [InlineData("10.2.2b", "10.2.2b")]
    [InlineData("7.7.0A", "7.7.0a")]
    [InlineData(" 6.0.1 ", "6.0.1")]
    [InlineData("1.0.2", "1.0.2")]
    public void Parse_normalizes_the_published_form(string text, string expected) =>
        Assert.Equal(expected, GameVersion.Parse(text).ToString());

    [Theory]
    [InlineData("")]
    [InlineData("10.2")]
    [InlineData("10.2.2.1")]
    [InlineData("10.2.2bb")]
    [InlineData("100.0.0")]
    [InlineData("v10.2.2")]
    [InlineData("10.2.2-ptb")]
    public void Parse_rejects_anything_but_a_version(string text)
    {
        Assert.False(GameVersion.TryParse(text, out _));
        Assert.Throws<FormatException>(() => GameVersion.Parse(text));
    }

    [Fact]
    public void Versions_order_by_major_minor_patch_then_suffix()
    {
        string[] expected = ["9.9.0", "9.10.0", "10.2.2", "10.2.2a", "10.2.2b", "10.3.0"];
        var shuffled = new[] { "10.3.0", "10.2.2b", "9.10.0", "10.2.2", "9.9.0", "10.2.2a" }.Select(GameVersion.Parse);

        Assert.Equal(expected, shuffled.Order().Select(version => version.ToString()));
    }

    [Fact]
    public void Sort_key_follows_the_version_order()
    {
        var versions = new[] { "6.0.1", "6.0.1a", "6.0.2", "6.1.0", "10.0.0" }.Select(GameVersion.Parse).ToList();

        Assert.Equal(versions.Select(version => version.SortKey).Order(), versions.Select(version => version.SortKey));
        Assert.True(GameVersion.Parse("10.2.2") < GameVersion.Parse("10.2.2a"));
        Assert.True(GameVersion.Parse("10.3.0") >= GameVersion.Parse("10.2.2b"));
    }

    [Fact]
    public void Equality_ignores_the_case_of_the_suffix() =>
        Assert.Equal(GameVersion.Parse("7.7.0A"), GameVersion.Parse("7.7.0a"));

    [Theory]
    [InlineData("6.1.2/6.1.3 | BUGFIX PATCH", "6.1.2", "6.1.3")]
    [InlineData("Updates 1.2.0 & 1.2.1", "1.2.0", "1.2.1")]
    [InlineData("7.3.3. Hotfix", "7.3.3")]
    [InlineData("10.2.2a Backend Bugfix Patch", "10.2.2a")]
    [InlineData("10.3.0 | Terrifier PTB Patch Notes", "10.3.0")]
    public void Find_all_extracts_the_versions_of_a_title(string title, params string[] expected) =>
        Assert.Equal(expected, GameVersion.FindAll(title).Select(version => version.ToString()));

    [Theory]
    [InlineData("Developer Update | May 2024")]
    [InlineData("PTB-to-Live Update | The Terrifier")]
    [InlineData("Build 110.2.3")]
    public void Find_all_returns_nothing_without_a_standalone_version(string title) =>
        Assert.Empty(GameVersion.FindAll(title));
}
