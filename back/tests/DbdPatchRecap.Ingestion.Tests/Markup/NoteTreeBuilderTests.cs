using DbdPatchRecap.Ingestion.Markup;
using DbdPatchRecap.Ingestion.Tests.Support;

namespace DbdPatchRecap.Ingestion.Tests.Markup;

public sealed class NoteTreeBuilderTests
{
    public static TheoryData<string> Fixtures => [.. SteamFixtures.All];

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Tree_text_matches_both_oracles(string fixture)
    {
        var content = SteamFixtures.Raw(fixture).Content;

        var lines = TextLines(NoteTreeBuilder.Build(content));

        Assert.Equal(LosslessOracle.Lines(content), lines);
        Assert.Equal(LosslessOracle.CharacterStream(content), LosslessOracle.CharacterStream(lines));
    }

    [Fact]
    public void List_items_without_closing_tag_nest_by_depth()
    {
        var root = NoteTreeBuilder.Build("[h1]Perks[/h1][list][*]Alpha[list][*]Beta[/list][*]Gamma[/list]");

        var heading = Assert.Single(root.Children);
        Assert.Equal(["Alpha", "Gamma"], heading.Children.Select(child => child.Text));
        Assert.Equal("Beta", Assert.Single(heading.Children[0].Children).Text);
    }

    [Fact]
    public void Bold_line_becomes_a_pseudo_heading_and_a_real_heading_closes_it()
    {
        var root = NoteTreeBuilder.Build("[h2]Content[/h2][b]The Xenomorph[/b]\n[list][*]Tail Attack is faster.[/list][h2]Bug Fixes[/h2][list][*]Fixed a crash.[/list]");

        Assert.Equal(["Content", "Bug Fixes"], root.Children.Select(child => child.Text));
        var pseudo = Assert.Single(root.Children[0].Children);
        Assert.Equal(NodeKind.Pseudo, pseudo.Kind);
        Assert.Equal("Tail Attack is faster.", Assert.Single(pseudo.Children).Text);
    }

    [Fact]
    public void Unformatted_label_without_list_falls_back_to_a_paragraph()
    {
        var root = NoteTreeBuilder.Build("BUG FIXES\nAdjusted certain matchmaking values\nFixed a crash.");

        var section = Assert.Single(root.Children);
        Assert.Equal(NodeKind.Pseudo, section.Kind);
        Assert.All(section.Children, child => Assert.Equal(NodeKind.Paragraph, child.Kind));
        Assert.Equal(2, section.Children.Count);
    }

    [Fact]
    public void Paragraph_inside_an_item_continues_that_item()
    {
        var root = NoteTreeBuilder.Build("[list][*][p][b]Best Gift Ever[/b]:[/p][p]Second paragraph.[/p][/*][/list]");

        var item = Assert.Single(root.Children);
        Assert.Equal("Best Gift Ever:", item.Text);
        Assert.Equal("Best Gift Ever", item.BoldPrefix);
        Assert.Equal("Second paragraph.", Assert.Single(item.Children).Text);
    }

    [Fact]
    public void Paragraph_right_before_a_list_parents_its_first_level_items()
    {
        var root = NoteTreeBuilder.Build("[h3]Perks[/h3]\nAutodidact:\n[list]\n[*] Decreased the penalty.\n[list][*] Nested.[/list]\n[/list]\nSolidarity:\n[list]\n[*] Increased the rate.\n[/list]");

        var heading = Assert.Single(root.Children);
        Assert.Equal(["Autodidact:", "Solidarity:"], heading.Children.Select(child => child.Text));
        var item = Assert.Single(heading.Children[0].Children);
        Assert.Equal("Decreased the penalty.", item.Text);
        Assert.Equal("Nested.", Assert.Single(item.Children).Text);
    }

    [Fact]
    public void Introduction_ends_with_its_list()
    {
        var root = NoteTreeBuilder.Build("[p]Under specific scenarios, you keep:[/p][list][*][p]Bloodpoints[/p][/*][/list][p]Later text.[/p][list][*]Separate.[/list]");

        Assert.Equal(["Under specific scenarios, you keep:", "Later text.", "Separate."], root.Children.Select(child => child.Text));
        Assert.Equal("Bloodpoints", Assert.Single(root.Children[0].Children).Text);
    }

    [Fact]
    public void Paragraph_separated_from_the_list_does_not_introduce_it()
    {
        var root = NoteTreeBuilder.Build("Autodidact:\n[img]https://example.test/a.png[/img]\n[list][*]Decreased the penalty.[/list]");

        Assert.Empty(root.Children[0].Children);
        Assert.Equal(NodeKind.Item, root.Children[^1].Kind);
    }

    internal static List<string> TextLines(NoteNode root) =>
        [.. root.Descendants().Where(node => node.Kind != NodeKind.Image).Select(node => node.Text)];
}
