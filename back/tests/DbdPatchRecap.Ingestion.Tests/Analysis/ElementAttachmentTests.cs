using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Tests.Support;

namespace DbdPatchRecap.Ingestion.Tests.Analysis;

/// <summary>Rattachement d'un bloc à son élément (ADR 0003, parseur-steam.md §6.2) : la tête du bloc nomme l'élément.</summary>
public sealed class ElementAttachmentTests
{
    [Theory]
    [InlineData("[h2]Perk Updates[/h2][list][*] Pop Goes the Weasel[list][*] After hooking a Survivor, the next generator you damage instantly loses 30% (was 20%) of its current progress.[/list][/list]", "perk:pop-goes-the-weasel")]
    [InlineData("[h3]Perk Updates[/h3][p][b]New Survivor Perks[/b][/p][list][*][p]Cross-Examination[/p][list][*][p]While in the Killer's Terror Radius, they leave Light Marks.[/p][/*][/list][/*][/list]", "perk:cross-examination")]
    [InlineData("[h2]Killer Updates[/h2][list][*] The Spirit[list][*] Increased the Haunting duration.[/list][/list]", "killer:the-spirit")]
    [InlineData("[h3]Killer Perk Updates[/h3][list][*][p][b]Franklin's Demise:[/b][/p][list][*][p]Increased aura reading range to 32/48/64 meters (was 32/32/32).[/p][/*][/list][/*][/list]", "perk:franklin-s-demise")]
    [InlineData("[h3]Perk Adjustments[/h3][b]Champion of Light (Alan Wake)[/b]\n[list]\n[*] When you are shining a flashlight, you have 50% Haste.\n[/list]", "perk:champion-of-light")]
    [InlineData("[h3]Killer Perk Updates[/h3][b]All-Shaking Thunder[/b]\n[list]\n[*] After you fall from a height, your lunge attack distance is increased by 75%.\n[/list]", "perk:all-shaking-thunder")]
    [InlineData("[h3]Killer Perk Updates[/h3][list][*][p][b]Deerstalker[/b] [i](Rework)[/i]:[/p][list][*][p]When a Survivor sees your aura, you see their aura.[/p][/*][/list][/*][/list]", "perk:deerstalker")]
    [InlineData("[h3]Survivor Perk Updates[/h3][list][*][p]This is Not Happening (Rework)[/p][list][*][p]Good basic Skill Check zones are 150/175/200% bigger. (NEW)[/p][/*][/list][/*][/list]", "perk:this-is-not-happening")]
    public void Head_that_only_names_an_element_attaches_the_block_to_it(string content, string element)
    {
        var block = Assert.Single(NoteSnippet.Parse(content).Blocks);

        Assert.Equal(element, block.ElementPath[^1].ElementKey);
        Assert.Equal("heading", block.ElementPath[^1].Rule);
        Assert.True(block.Lines[0].Heading);
    }

    [Theory]
    [InlineData("Franklin's Demise")]
    [InlineData("Memorial Flower")]
    [InlineData("High Current Upgrade")]
    public void Name_containing_a_system_word_is_not_a_section_label(string name) =>
        Assert.Null(SectionRules.Match(name));

    [Theory]
    [InlineData("Rifts")]
    [InlineData("Ranked Matchmaking")]
    [InlineData("Hatches")]
    [InlineData("Hook Timer Division")]
    public void System_words_still_match_their_variants(string label) =>
        Assert.Equal(Category.Systems, SectionRules.Match(label)?.Category);

    [Fact]
    public void Name_paragraph_followed_by_its_list_is_one_block_of_that_element()
    {
        var note = NoteSnippet.Parse(
            "[h3]Survivor Perk Updates[/h3]\nAutodidact:\n[list]\n[*] Decreased the initial progress penalty to 15%. (was 25%)\n[/list]\n"
            + "Solidarity:\n[list]\n[*] Increased the heal conversion rate to 50/60/70%. (was 40/45/50%)\n[/list]");

        Assert.Equal(
            [["perk:autodidact"], ["perk:solidarity"]],
            note.Blocks.Select(block => block.ElementPath.Select(link => link.ElementKey).ToArray()));
        Assert.All(note.Blocks, block => Assert.Equal([true, false], block.Lines.Select(line => line.Heading)));
    }

    [Fact]
    public void New_killer_perk_ends_its_path_on_the_perk()
    {
        var note = NoteSnippet.Parse(
            "[h2]New Killer: The Unknown[/h2][b]Perks[/b]\n[list]\n[*] Unbound\n[list]\n[*] This perk activates for 24/27/30 seconds after a Survivor becomes injured by any means.\n[/list]\n[/list]");

        var block = Assert.Single(note.Blocks);
        Assert.Equal(["killer:the-unknown", "perk:unbound"], block.ElementPath.Select(link => link.ElementKey));
        Assert.Contains(Nature.Addition, block.Natures);
        Assert.Equal(["This perk activates for 24/27/30 seconds after a Survivor becomes injured by any means."], Assert.Single(note.ElementStates).Lines);
    }

    [Fact]
    public void Family_prefix_alone_is_not_the_name()
    {
        var block = Assert.Single(NoteSnippet.Parse(
            "[h2]New Survivor: Sable Ward[/h2][b]Perks[/b]\n[list]\n[*] Invocation: Weaving Spiders\n[list]\n[*] When in the Basement near the circle, press the ability button to begin the Invocation.\n[/list]\n[/list]").Blocks);

        Assert.Equal("perk:invocation-weaving-spiders", block.ElementPath[^1].ElementKey);
    }

    [Theory]
    [InlineData("[h3]Add-ons[/h3][list][*] Common[list][*] Increases the duration by 5%.[/list][/list]")]
    [InlineData("[h3]Perk Updates[/h3][list][*] Characters' Bio Pages[list][*] Re-added Power and Perks previews on Bio page.[/list][/list]")]
    public void Unknown_bare_head_stays_a_description_line(string content)
    {
        var note = NoteSnippet.Parse(content);

        var block = Assert.Single(note.Blocks);
        Assert.Empty(block.ElementPath);
        Assert.Empty(note.DiscoveredElements);
        Assert.False(block.Lines[0].Heading);
    }

    [Fact]
    public void Bare_add_on_head_under_a_killer_add_ons_title_discovers_the_add_on()
    {
        var note = NoteSnippet.Parse(
            "[p][b]The First's Add-Ons[/b][/p][list][*][p]Bead Maze[/p][list][*][p]Now increases Worldbreaker Timer for 2.5 seconds for each living Survivor.[/p][/*][/list][/*][/list]");

        var block = Assert.Single(note.Blocks);
        Assert.Equal(["killer:the-first", "addon:bead-maze"], block.ElementPath.Select(link => link.ElementKey));
        Assert.Equal("killer:the-first", Assert.Single(note.DiscoveredElements).OwnerKey);
    }

    [Fact]
    public void Bare_head_recognises_an_add_on_of_the_section_killer()
    {
        var inkEgg = new CatalogEntry("addon:ink-egg", ElementKind.Addon, "Ink Egg", Role.Killer, "killer:the-artist", ElementOrigin.Discovered, []);

        var note = NoteSnippet.Parse(
            "[h2]Killer Tweaks[/h2][h3]The Artist[/h3][list][*] Ink Egg[list][*] Increase the maximum capacity of Dire Crows by 1.[/list][/list]",
            discovered: [inkEgg]);

        Assert.Equal(["killer:the-artist", "addon:ink-egg"], Assert.Single(note.Blocks).ElementPath.Select(link => link.ElementKey));
    }

    [Fact]
    public void Add_on_named_in_its_sentence_is_the_block_element()
    {
        var note = NoteSnippet.Parse(
            "[b]The Legion Add-Ons:[/b]\n[list]\n[*] The Mural Sketch add-on now grants an additional 0.08m/s movement speed per hit (was 0.1m/s)\n[/list]");

        Assert.Equal(["killer:the-legion", "addon:mural-sketch"], Assert.Single(note.Blocks).ElementPath.Select(link => link.ElementKey));
    }

    [Fact]
    public void Italic_add_on_names_open_their_own_blocks()
    {
        var note = NoteSnippet.Parse(
            "[h3]Killer Updates[/h3][b]The Blight - Addons[/b]\n[i]Compound Thirty-Three[/i]\n[list][*] Rush tokens are capped at 5. (was 3)\n[*] Increases Rush duration by 11%. (was 33%)[/list]\n"
            + "[i]Iridescent Blight Tag[/i]\n[list][*] Increases Rush speed by 10%. (was 20%)[/list]");

        Assert.Equal(
            [["killer:the-blight", "addon:compound-thirty-three"], ["killer:the-blight", "addon:iridescent-blight-tag"]],
            note.Blocks.Select(block => block.ElementPath.Select(link => link.ElementKey).ToArray()));
        Assert.All(note.Blocks, block => Assert.DoesNotContain(block.Lines, line => line.DevNote));
        Assert.Equal([3, 2], note.Blocks.Select(block => block.Lines.Count));
    }

    [Fact]
    public void Introduction_and_its_unnamed_list_form_one_block()
    {
        var block = Assert.Single(NoteSnippet.Parse(
            "[h2]Features[/h2][h3]Surrender Option[/h3]Under specific scenarios, it will be possible to Surrender during a trial and retain some progress including:\n"
            + "[list]\n[*] Bloodpoints\n[*] Match XP\n[/list]").Blocks);

        Assert.Equal([0, 1, 1], block.Lines.Select(line => line.Depth));
    }

    [Fact]
    public void Introduction_of_named_entries_leaves_each_entry_its_block()
    {
        var note = NoteSnippet.Parse(
            "[h2]Perk Updates[/h2]The following perks were changed:\n[list]\n[*] Iron Will: Increased the grunts of pain reduction to 100%.\n[*] Solidarity: Increased the heal conversion rate to 70%.\n[/list]");

        Assert.Equal(3, note.Blocks.Count);
        Assert.Equal(["perk:iron-will", "perk:solidarity"], note.Blocks.Skip(1).Select(block => block.ElementPath[^1].ElementKey));
    }

    [Fact]
    public void Italic_note_before_a_list_stays_a_developer_note()
    {
        var note = NoteSnippet.Parse(
            "[h2]Perk Updates[/h2][list][*] Increased the healing speed.[/list][i]Intentions are as follows:[/i]\n[list]\n[*] Make healing faster.\n[/list]");

        Assert.Equal(2, note.Blocks.Count);
        Assert.True(note.Blocks[0].Lines[^1].DevNote);
        Assert.Equal("Make healing faster.", Assert.Single(note.Blocks[1].Lines).Text);
    }

    [Fact]
    public void Change_citing_only_killers_without_a_topical_title_takes_the_killer_category()
    {
        var block = Assert.Single(NoteSnippet.Parse(
            "[h2]Features[/h2][h3]Terror Radius[/h3][list][*] Increased The Hillbilly and The Blight's Terror Radius to 40 meters (was 32 meters)[/list]").Blocks);

        Assert.Equal(Category.Killers, block.Category);
        Assert.Empty(block.ElementPath);
        Assert.Equal(["killer:the-hillbilly", "killer:the-blight"], block.Mentions.Select(link => link.ElementKey));
    }

    [Fact]
    public void Repeated_new_perk_of_a_bugfix_patch_is_not_an_addition()
    {
        var block = Assert.Single(FixtureArchive.Parsed("10.0.3-live").Blocks, block => block.Lines[0].Text == "Cross-Examination");

        Assert.Equal(["perk:cross-examination"], block.ElementPath.Select(link => link.ElementKey));
        Assert.DoesNotContain(Nature.Addition, block.Natures);
        Assert.Contains(NatureRules.SectionNewRepeat, block.NatureRules);
    }

    [Fact]
    public void Every_perk_update_of_8_1_0_is_attached_to_its_perk()
    {
        var note = FixtureArchive.Parsed("8.1.0-live");
        string[] perks =
        [
            "darkness-revealed", "im-all-ears", "trail-of-torment", "oppression", "dragons-grip", "machine-learning",
            "autodidact", "empathic-connection", "iron-will", "resurgence", "solidarity", "babysitter",
        ];

        foreach (var perk in perks)
        {
            var block = Assert.Single(note.Blocks, block => block.Role == BlockRole.Change && block.ElementPath.Any(link => link.ElementKey == $"perk:{perk}"));
            Assert.True(block.Lines[0].Heading, perk);
            Assert.Contains(block.Lines, line => line.Status == LineStatus.Delta);
        }
    }

    [Fact]
    public void New_perks_of_7_6_0_end_on_the_perk_and_add_it()
    {
        var note = FixtureArchive.Parsed("7.6.0-live");

        foreach (var (owner, perk) in new[] { ("killer:the-unknown", "perk:unforeseen"), ("survivor:sable-ward", "perk:wicked") })
        {
            var block = Assert.Single(note.Blocks, block => block.Role == BlockRole.Change && block.ElementPath.Count > 0 && block.ElementPath[^1].ElementKey == perk);
            Assert.Equal([owner, perk], block.ElementPath.Select(link => link.ElementKey));
            Assert.Contains(Nature.Addition, block.Natures);
        }
    }

    [Fact]
    public void Killers_cited_out_of_their_section_keep_mentions_and_take_their_category()
    {
        var block = Assert.Single(FixtureArchive.Parsed("8.6.0-live").Blocks, block => block.Lines[0].Text.StartsWith("Increased The Hillbilly and The Blight's Terror Radius", StringComparison.Ordinal));

        Assert.Equal(Category.Killers, block.Category);
        Assert.Empty(block.ElementPath);
        Assert.Equal(["killer:the-hillbilly", "killer:the-blight"], block.Mentions.Select(link => link.ElementKey));
    }
}
