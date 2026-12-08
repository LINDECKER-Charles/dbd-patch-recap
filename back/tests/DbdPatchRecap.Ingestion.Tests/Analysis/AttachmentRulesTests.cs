using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Tests.Support;

namespace DbdPatchRecap.Ingestion.Tests.Analysis;

/// <summary>
/// Rattachements au-delà de la tête du bloc (parseur-steam.md §6.2) : killer porté aux libellés frères, marques d'add-on,
/// add-on cité dans la phrase, sujet de phrase, liste d'éléments, killer seul cité ; et catégories de section qui en dépendent.
/// </summary>
public sealed class AttachmentRulesTests
{
    private static readonly CatalogEntry Flail = new("item:flail", ElementKind.Item, "Flail", Role.Killer, "killer:the-terrifier", ElementOrigin.Discovered, []);
    private static readonly CatalogEntry DuctTape = new("addon:duct-tape", ElementKind.Addon, "Duct Tape", Role.Killer, "killer:the-terrifier", ElementOrigin.Discovered, []);

    [Theory]
    [InlineData("Basekit")]
    [InlineData("Style Ranks")]
    [InlineData("S-Rank")]
    [InlineData("Main Event")]
    public void Killer_label_carries_to_its_mechanic_sibling_sections(string label)
    {
        var note = FixtureArchive.Parsed("9.5.0-live");
        var section = note.Sections.First(section => section.Label == label);
        var blocks = note.Blocks.Where(block => block.SectionOrdinal == section.Ordinal).ToList();

        Assert.NotEmpty(blocks);
        Assert.All(blocks, block =>
        {
            Assert.Equal(new ElementLink("killer:the-trickster", "section_sibling"), block.ElementPath[0]);
            Assert.Equal(Category.Killers, block.Category);
        });
    }

    [Fact]
    public void Next_killer_label_ends_the_carried_killer()
    {
        var note = FixtureArchive.Parsed("9.5.0-live");
        var first = note.Sections.First(section => section.Label == "The First");

        Assert.All(
            note.Blocks.Where(block => block.SectionOrdinal == first.Ordinal),
            block => Assert.Equal("killer:the-first", block.ElementPath[0].ElementKey));
    }

    [Fact]
    public void Basekit_of_a_killer_is_a_killer_change()
    {
        var note = FixtureArchive.Parsed("8.1.0-live");
        var basekit = note.Sections.First(section => section.Label.StartsWith("The Knight - Basekit", StringComparison.Ordinal));

        Assert.Equal(Category.Killers, basekit.Category);
        Assert.All(note.Blocks.Where(block => block.SectionOrdinal == basekit.Ordinal), block => Assert.Equal(Category.Killers, block.Category));
    }

    [Fact]
    public void Map_of_the_realm_is_the_knight_add_on()
    {
        var block = Assert.Single(FixtureArchive.Parsed("8.1.0-live").Blocks, block => block.Lines[0].Text == "Map of the Realm:");

        Assert.Equal(["killer:the-knight", "addon:map-of-the-realm"], block.ElementPath.Select(link => link.ElementKey));
        Assert.Equal(Category.Addons, block.Category);
    }

    [Theory]
    [InlineData("Map of the Realm:")]
    [InlineData("Mischief List")]
    [InlineData("Mother-Daughter Ring - the movement speed bonus has been reduced to 25% (was 40%)")]
    public void Add_on_name_is_not_a_section_label(string label) =>
        Assert.Null(SectionRules.Match(label));

    [Theory]
    [InlineData("Treatment Theatre map update")]
    [InlineData("Eyrie of Crows Map")]
    [InlineData("Autohaven Wreckers Realm")]
    public void Map_labels_still_match(string label) =>
        Assert.Equal(Category.Maps, SectionRules.Match(label)?.Category);

    [Theory]
    [InlineData("Halloween DLC Changes")]
    [InlineData("Hellraiser DLC Changes")]
    [InlineData("Misc")]
    [InlineData("Miscellaneous")]
    [InlineData("Other")]
    public void Dlc_and_catch_all_labels_are_generic(string label)
    {
        var match = SectionRules.Match(label);

        Assert.NotNull(match);
        Assert.True(match.Generic);
        Assert.Equal(Category.Other, match.Category);
    }

    [Fact]
    public void Add_ons_label_under_a_killer_opens_one_block_per_add_on()
    {
        var note = FixtureArchive.Parsed("6.7.0-live");

        Assert.Equal(
            ["killer:the-oni", "addon:blackened-toenail"],
            Assert.Single(note.Blocks, block => block.Lines[0].Text.StartsWith("Blackened Toenail:", StringComparison.Ordinal)).ElementPath.Select(link => link.ElementKey));
        Assert.Equal(
            ["killer:the-nightmare", "addon:sheep-block"],
            Assert.Single(note.Blocks, block => block.Lines[0].Text.StartsWith("Sheep Block:", StringComparison.Ordinal)).ElementPath.Select(link => link.ElementKey));
    }

    [Fact]
    public void Add_on_marker_in_a_bare_head_discovers_the_add_on()
    {
        var note = FixtureArchive.Parsed("6.7.0-live");
        var block = Assert.Single(note.Blocks, block => block.Lines[0].Text == "Scarlet Egg Add-On");

        Assert.Equal(["killer:the-executioner", "addon:scarlet-egg"], block.ElementPath.Select(link => link.ElementKey));
        Assert.Contains(note.DiscoveredElements, element => element is { Key: "addon:scarlet-egg", OwnerKey: "killer:the-executioner" });
    }

    [Fact]
    public void Dash_prefix_under_a_killer_names_its_add_on()
    {
        var note = NoteSnippet.Parse(
            "[h2]Killer Updates[/h2][h3]The Spirit[/h3][list][*] Mother-Daughter Ring - the movement speed bonus has been reduced to 25% (was 40%)[/list]");

        Assert.Equal(["killer:the-spirit", "addon:mother-daughter-ring"], Assert.Single(note.Blocks).ElementPath.Select(link => link.ElementKey));
        Assert.Equal(ElementKind.Addon, Assert.Single(note.DiscoveredElements).Kind);
    }

    [Fact]
    public void Add_on_cited_in_its_sentence_is_the_block_element_without_state()
    {
        var note = NoteSnippet.Parse(
            "[h2]Killer Updates[/h2][h3]The Terrifier[/h3][list][*] Reduced the cooldown reduction effect of the Duct Tape addon to 3s[/list]");

        var block = Assert.Single(note.Blocks);
        Assert.Equal(["killer:the-terrifier", "addon:duct-tape"], block.ElementPath.Select(link => link.ElementKey));
        Assert.Equal("sentence", block.ElementPath[^1].Rule);
        Assert.Equal(new DiscoveredElement("addon:duct-tape", ElementKind.Addon, "Duct Tape", Role.Killer, "killer:the-terrifier"), Assert.Single(note.DiscoveredElements));
        Assert.Empty(note.ElementStates);
    }

    [Fact]
    public void Power_form_with_a_dash_prefix_is_not_an_add_on()
    {
        var note = NoteSnippet.Parse(
            "[h2]Killer Updates[/h2][h3]Dracula[/h3][list][*] Vampire Form - Increase Hellfire cooldown to 10 seconds (was 7)[/list]");

        Assert.DoesNotContain(note.DiscoveredElements, element => element.Kind == ElementKind.Addon);
    }

    [Fact]
    public void Add_on_cited_in_a_fix_is_not_attached()
    {
        var note = NoteSnippet.Parse(
            "[h2]Bug Fixes[/h2][list][*] Fixed an issue where the Duct Tape addon did not reduce The Terrifier's cooldown.[/list]",
            discovered: [DuctTape]);

        Assert.DoesNotContain(Assert.Single(note.Blocks).ElementPath, link => link.ElementKey == "addon:duct-tape");
    }

    [Fact]
    public void Single_word_add_on_family_is_not_cited()
    {
        var note = NoteSnippet.Parse(
            "[h2]Killer Updates[/h2][h3]The Wraith[/h3][list][*] Reduced the Windstorm addon move speed bonuses to compensate for the above speed changes[/list]");

        Assert.Equal(["killer:the-wraith"], Assert.Single(note.Blocks).ElementPath.Select(link => link.ElementKey));
        Assert.Empty(note.DiscoveredElements);
    }

    [Fact]
    public void Sentence_subject_owned_by_the_section_killer_is_the_block_element()
    {
        var note = NoteSnippet.Parse(
            "[h2]Killer Updates[/h2][h3]The Terrifier[/h3][list][*] Flail can now hit Survivors standing behind a pallet.[/list]",
            discovered: [Flail]);

        var block = Assert.Single(note.Blocks);
        Assert.Equal(new ElementLink("item:flail", "subject"), block.ElementPath[^1]);
        Assert.Equal("killer:the-terrifier", block.ElementPath[0].ElementKey);
        Assert.Empty(note.ElementStates);
    }

    [Theory]
    [InlineData("Flail and Duct Tape now deal more damage.")]
    [InlineData("\"Flail\" changes:")]
    public void Joined_or_quoted_subject_is_not_one_element(string sentence)
    {
        var note = NoteSnippet.Parse(
            $"[h2]Killer Updates[/h2][h3]The Terrifier[/h3][list][*] {sentence}[/list]",
            discovered: [Flail, DuctTape]);

        Assert.DoesNotContain(Assert.Single(note.Blocks).ElementPath, link => link.Rule == "subject");
    }

    [Theory]
    [InlineData("Blood Echo", "perk:blood-echo")]
    [InlineData("Sloppy Butcher", "perk:sloppy-butcher")]
    [InlineData("Vigil", "perk:vigil")]
    public void Element_listed_under_an_affected_elements_label_is_attached(string name, string element)
    {
        var block = Assert.Single(FixtureArchive.Parsed("7.6.0-live").Blocks, block => block.Lines[0].Text == name);

        Assert.Equal([new ElementLink(element, "listed")], block.ElementPath);
    }

    [Theory]
    [InlineData("Broken Hilt (Knight)", "killer:the-knight", "addon:broken-hilt")]
    [InlineData("Blind Warrior - White (Wraith)", "killer:the-wraith", "addon:blind-warrior-white")]
    [InlineData("Rusted Spike (Deathslinger)", "killer:the-deathslinger", "addon:rusted-spike")]
    public void Add_on_listed_with_its_killer_in_parentheses_belongs_to_that_killer(string line, string killer, string addon)
    {
        var note = FixtureArchive.Parsed("7.6.0-live");
        var block = Assert.Single(note.Blocks, block => block.Lines[0].Text == line);

        Assert.Equal([new ElementLink(killer, "listed"), new ElementLink(addon, "listed")], block.ElementPath);
        Assert.Contains(note.DiscoveredElements, element => element.Key == addon && element.OwnerKey == killer && element.Role == Role.Killer);
        Assert.DoesNotContain(note.ElementStates, state => state.ElementKey == addon);
    }

    [Fact]
    public void Parenthesis_that_is_not_a_killer_names_no_owner()
    {
        var note = NoteSnippet.Parse("[h2]Affected Add-Ons[/h2][list][*]Rusted Spike (Rare)[*]Begrimed Chains (Hillbilly)[/list]");

        Assert.Empty(note.Blocks[0].ElementPath);
        Assert.Equal(["killer:the-hillbilly", "addon:begrimed-chains"], note.Blocks[1].ElementPath.Select(link => link.ElementKey));
        Assert.Equal("addon:begrimed-chains", Assert.Single(note.DiscoveredElements).Key);
    }

    [Fact]
    public void Killer_named_alone_in_a_general_section_attaches_the_block()
    {
        var block = Assert.Single(FixtureArchive.Parsed("6.7.0-live").Blocks, block => block.Lines[0].Text == "The Nurse can no longer be Lightburned out of her Blinks.");

        Assert.Equal([new ElementLink("killer:the-nurse", "mention_single")], block.ElementPath);
        Assert.Equal(Category.Killers, block.Category);
    }

    [Fact]
    public void Power_and_its_killer_named_alone_attach_an_untitled_hotfix()
    {
        var block = Assert.Single(NoteSnippet.Parse(
            "[list][*] Reverted the Divine Light curve window while Zealous to 0.6s (was 0.8s)[/list]").Blocks);

        Assert.Equal(
            [new ElementLink("killer:the-judgment", "mention_single"), new ElementLink("power:the-judgment", "mention_single")],
            block.ElementPath);
        Assert.Equal(Category.Killers, block.Category);
    }

    [Fact]
    public void Short_title_then_first_sentence_open_the_block()
    {
        var block = Assert.Single(NoteSnippet.Parse(
            "[h2]Content[/h2][list][*] Static Blast[list][*] Static Blast is a new mechanic for The Doctor. It replaces Treatment Mode.[/list][/list]").Blocks);

        Assert.Equal([new ElementLink("killer:the-doctor", "mention_single")], block.ElementPath);
    }

    [Theory]
    [InlineData("[h2]Features[/h2][h3]Field of View Settings[/h3][list][*] There is a new settings option in DbD! Players facing The Nurse can now adjust their FOV.[/list]")]
    [InlineData("[h2]Content[/h2][list][*] Hemorrhage Rework[list][*] New Effect: Survivors affected by the Hemorrhage Status Effect have their healing progression regress.[*] The Nurse is affected as well.[/list][/list]")]
    [InlineData("[h2]Features[/h2][h3]Killer-specific Improvements[/h3][list][*] Bots now know to crouch to avoid triggering The Hag's Phantasm Traps.[/list]")]
    [InlineData("[h2]Archive Challenges[/h2][list][*] \"Dark Triumph\" Killer Challenge: As The Executioner, Survivors who die inside a cage count.[/list]")]
    [InlineData("[h2]Map Updates[/h2][list][*] Updated the vault spawns of the Doctor's Office in Treatment Theatre.[/list]")]
    public void Killer_named_only_as_context_does_not_attach_the_block(string content)
    {
        var block = Assert.Single(NoteSnippet.Parse(content).Blocks);

        Assert.Empty(block.ElementPath);
        Assert.NotEmpty(block.Mentions);
    }

    [Fact]
    public void Global_system_label_under_a_killer_stays_a_system()
    {
        var note = NoteSnippet.Parse(
            "[h2]Killer Updates[/h2][h3]The Hag[/h3][b]Basekit[/b]\n[list][*] Phantasm Traps now last 10 seconds longer.[/list]\n"
            + "[b]Bot Improvements[/b]\n[list][*] Bots now crouch near Phantasm Traps.[/list]");

        Assert.Equal(Category.Killers, note.Sections.Single(section => section.Label == "Basekit").Category);
        Assert.Equal(Category.Systems, note.Sections.Single(section => section.Label == "Bot Improvements").Category);
    }

    [Fact]
    public void Fixes_since_ptb_are_ptb_fixes()
    {
        var block = Assert.Single(FixtureArchive.Parsed("6.7.0-live").Blocks, block => block.Lines[0].Text == "We've done the following fixes since PTB:");

        Assert.Equal(BlockRole.PtbFix, block.Role);
    }

    private const string TerritorialImperative =
        "[h2]Killer Perk Updates[/h2][b]Territorial Imperative[/b]\n[list][*] Unlocks potential in one's aura reading ability. Survivors' auras "
        + "are revealed to you for 4/5/6 seconds when they enter the basement.";

    private const string RememberMe = "[*] Remember Me: You become obsessed with one survivor. The obsession is not affected by Remember Me.";

    [Fact]
    public void Trailing_line_named_after_another_perk_is_its_own_block()
    {
        var note = NoteSnippet.Parse($"{TerritorialImperative}{RememberMe}[/list]");

        Assert.Equal(2, note.Blocks.Count);
        Assert.Equal([new ElementLink("perk:territorial-imperative", "heading")], note.Blocks[0].ElementPath);
        Assert.DoesNotContain(note.Blocks[0].Mentions, link => link.ElementKey == "perk:remember-me");
        Assert.Equal([new ElementLink("perk:remember-me", "prefix")], note.Blocks[1].ElementPath);
        Assert.Equal(Category.Perks, note.Blocks[1].Category);

        // La tête ne redonne plus que sa propre description : c'est son état.
        Assert.Equal("perk:territorial-imperative", Assert.Single(note.ElementStates).ElementKey);
    }

    [Theory]
    [InlineData($"{TerritorialImperative}{RememberMe}[*] Its effect lasts until the end of the trial.[/list]")]
    [InlineData("[h2]Map Changes[/h2][b]Coldwind Farm[/b]\n[list][*] Reduced the safety of several windows.[*] Torment Creek: Reduced the safety of the window in the silo.[/list]")]
    public void Named_line_followed_by_more_text_or_of_another_kind_stays_in_its_block(string content)
    {
        var block = Assert.Single(NoteSnippet.Parse(content).Blocks);

        Assert.Single(block.ElementPath);
    }

    [Theory]
    [InlineData("UX - Singularity's Podding and Controlling", "killer:the-singularity")]
    [InlineData("UX - Knight Guard's Chase", "killer:the-knight")]
    public void Section_label_names_a_killer_without_its_article(string label, string killer)
    {
        var note = FixtureArchive.Parsed("8.1.0-live");
        var section = note.Sections.Single(section => section.Label == label);
        var blocks = note.Blocks.Where(block => block.SectionOrdinal == section.Ordinal).ToList();

        Assert.NotEmpty(blocks);
        Assert.All(blocks, block => Assert.Equal([new ElementLink(killer, "section")], block.ElementPath));
    }

    [Fact]
    public void Fixes_under_a_new_killer_announcement_are_neither_the_killer_nor_new_content()
    {
        var note = FixtureArchive.Parsed("10.0.0-live");
        var fixes = note.Sections.Single(section => section.Label == "BUG FIXES");
        var power = note.Sections.Single(section => section.Label == "NEW KILLER POWER:");

        Assert.All(note.Blocks.Where(block => block.SectionOrdinal == fixes.Ordinal), block =>
        {
            Assert.Empty(block.ElementPath);
            Assert.NotEqual(Category.NewContent, block.Category);
        });
        Assert.All(note.Blocks.Where(block => block.SectionOrdinal == power.Ordinal), block =>
        {
            Assert.Equal(new ElementLink("killer:the-slasher", "section_new"), block.ElementPath[0]);
            Assert.Equal(Category.NewContent, block.Category);
        });
    }

    [Fact]
    public void Survivor_item_add_on_under_a_killer_title_is_not_the_killer_s()
    {
        var block = Assert.Single(NoteSnippet.Parse(
            "[h2]Updated Killer: The Onryo[/h2][h3]Toolbox Add-On Updates[/h3][list][*] Brand New Part - new functionality:"
            + "[list][*] Toolbox Repair action is replaced with Install Brand New Part.[/list][/list]").Blocks);

        Assert.Equal("addon:brand-new-part", Assert.Single(block.ElementPath).ElementKey);
    }

    [Fact]
    public void New_map_announced_with_its_realm_is_the_map()
    {
        var note = FixtureArchive.Parsed("7.0.0-live");
        var map = note.Sections.Single(section => section.Label == "Map" && section.Path is [.., "New Map: Dvarka Deepwood - Toba Landing", _]);

        Assert.All(
            note.Blocks.Where(block => block.SectionOrdinal == map.Ordinal),
            block => Assert.Equal([new ElementLink("realm:toba-landing", "section_new")], block.ElementPath));
    }

    [Theory]
    [InlineData("[h2]Gameplay Features[/h2][list][*] Call of Brine[list][*] Increased duration to 70 seconds (was 60 seconds).[/list][/list]")]
    [InlineData("[h2]Killer Perks[/h2][h3]Monstrous Shrine[/h3][list][*] Scourge Hooks grant 10/15/20% faster Entity progression.[/list]")]
    public void Perk_change_under_a_catch_all_or_system_label_is_a_perk_change(string content)
    {
        var block = Assert.Single(NoteSnippet.Parse(content).Blocks);

        Assert.StartsWith("perk:", block.ElementPath[^1].ElementKey, StringComparison.Ordinal);
        Assert.Equal(Category.Perks, block.Category);
    }

    [Fact]
    public void Perk_announced_as_new_content_stays_new_content()
    {
        var block = Assert.Single(NoteSnippet.Parse(
            "[h2]New Content[/h2][list][*] Call of Brine[list][*] Gain a token each time a generator is damaged.[/list][/list]").Blocks);

        Assert.Equal("perk:call-of-brine", block.ElementPath[^1].ElementKey);
        Assert.Equal(Category.NewContent, block.Category);
    }
}
