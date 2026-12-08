using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Tests.Support;

namespace DbdPatchRecap.Ingestion.Tests.Analysis;

/// <summary>Texte complet d'un élément (ADR 0006, parseur-steam.md §8.1) : une description entière, jamais un journal.</summary>
public sealed class ElementStateTests
{
    [Theory]
    [InlineData("[h1]Survivor Perks[/h1][b]Self-Care[/b]\n[list]\n[*] Reduced the self heal speed to 25/30/35% (was 50%)\n[*] Removed Med-Kit efficiency bonus\n[/list]")]
    [InlineData("[h3]Survivor Perk Updates[/h3][list][*][p][b]Tenacity:[/b][/p][list][*][p]Re-added the ability to recover while crawling.[/p][/*][*][p]Increased Haste effect to 30/40/50% [i](was 15/20/25).[/i][/p][/*][/list][/*][/list]")]
    [InlineData("[h3]Killer Perk Updates[/h3][list][*] [b]Bitter Murmur[/b]\nHaste decreased to 8% (was 13%)\nAura reveal from x2 to x3 seconds.\n[/list]")]
    [InlineData("[h3]Survivor Perk Updates[/h3][b]Adrenaline[/b]\n[list]\n[*] Burst of speed now lasts 3 seconds (was 5 seconds).\n[*] Adrenaline no longer activates if you are hooked or carried when the Gates are powered.\n[/list]")]
    [InlineData("[h3]Killer Perk Updates[/h3][list][*] Knock Out (Rework):\n[list][*] Knock Out: Increased the Hindered duration to 5 seconds (up from 4 seconds).[/list][/list]")]
    [InlineData("[h3]Survivor Perk Updates[/h3][b]Lithe[/b]\n[list]\n[*] Lithe: Increased the Haste duration to 4 seconds.\n[*] After performing a rushed vault, break into a sprint at 150% of your normal running speed for 4 seconds. (was 3 seconds)\n[/list]")]
    [InlineData("[h3]Survivor Perk Updates[/h3][b]Lithe[/b]\n[list]\n[*] Lithe - Reduced the Exhausted duration to 40 seconds.\n[*] After performing a rushed vault, break into a sprint at 150% of your normal running speed for 4 seconds. (was 3 seconds)\n[/list]")]
    [InlineData("[h3]Survivor Perk Updates[/h3][b]Lithe[/b]\n[list]\n[*] After performing a rushed vault, break into a sprint at 150% of your normal running speed for 3 seconds. (was 4 seconds)\n[*] Causes the Exhausted status effect for 50% of the time (40 seconds, instead of 60 seconds).\n[/list]")]
    [InlineData("[h3]Killer Perk Updates[/h3][list][*][b]Sloppy Butcher[/b][list][*]Modified to account for the Hemorrhage Rework[*]Increases the rate at which healing progression is lost by 15/20/25% (was increasing bleeding frequency by 50/75/100%)[/list][/list]")]
    public void Changelog_block_is_not_a_state(string content)
    {
        var note = NoteSnippet.Parse(content);

        Assert.Empty(note.ElementStates);
        Assert.DoesNotContain(note.Blocks, block => block.FullText);
    }

    /// <remarks>
    /// Une ligne « Nom: » finale forme son propre bloc (<see cref="AttachmentRulesTests.Trailing_line_named_after_another_perk_is_its_own_block"/>) :
    /// suivie d'une autre ligne, elle reste dans le bloc, qui décrit alors deux perks.
    /// </remarks>
    [Fact]
    public void Block_describing_two_perks_is_not_a_state()
    {
        var note = NoteSnippet.Parse(
            "[h2]Perk Updates[/h2][b]Territorial Imperative[/b]\n[list]\n[*] Unlocks potential in one's aura reading ability. Survivors' auras are revealed to you for 4/5/6 seconds when they enter the basement.\n"
            + "[*] Remember Me: You become obsessed with one survivor. Each time your Obsession loses a health state, gain 1 token, up to 2/3/4.\n"
            + "[*] Territorial Imperative can only be triggered once every 45 seconds.\n[/list]");

        Assert.Single(note.Blocks);
        Assert.Empty(note.ElementStates);
    }

    [Fact]
    public void Line_naming_another_element_of_the_same_kind_after_a_dash_is_not_a_state()
    {
        var note = NoteSnippet.Parse(
            "[h3]Perk Updates[/h3][b]Made For This[/b]\n[list]\n[*] This perk activates while you are in the injured state. (NEW)\n[*] Surge - Demogorgon perk\n[/list]");

        Assert.Empty(note.ElementStates);
    }

    [Fact]
    public void Line_naming_an_element_of_another_kind_after_a_dash_describes_an_effect()
    {
        // Fog Vial n'est connu que découvert par une autre note (9.1.0) : sans lui, le test ne verrait rien.
        var fogVial = new CatalogEntry("item:fog-vial", ElementKind.Item, "Fog Vial", Role.Survivor, null, ElementOrigin.Discovered, []);
        var note = NoteSnippet.Parse(
            "[h3]Survivor Perk Updates[/h3][b]Best Gift Ever:[/b]\n[list]\n[*] At the start of the trial, you earn 4/5/6 Tokens.\n"
            + "[*] Flashlight - Whenever you pallet-stun the Killer, they are also blinded for 2s. (was \"whenever you stun the Killer\")\n"
            + "[*] Fog Vial - Whenever you fast-vault, for 5s, your scratch marks disappear 50% faster.\n[/list]",
            discovered: [fogVial]);

        var state = Assert.Single(note.ElementStates, state => state.ElementKey == "perk:best-gift-ever");
        Assert.Equal("Fog Vial - Whenever you fast-vault, for 5s, your scratch marks disappear 50% faster.", state.Lines[^1]);
    }

    [Fact]
    public void Change_notes_stay_out_of_the_state()
    {
        var note = NoteSnippet.Parse(
            "[h3]Killer Perk Updates[/h3][b]Grim Embrace[/b]\n[list]\n"
            + "[*] Each time a Survivor is hooked for the first time, gain a Token. (new functionality)\n"
            + "[*] Upon reaching 4 Tokens, The Entity instead blocks all Generators for 40 seconds. (Increased times, added proximity clause)\n"
            + "[*] Then, this Perk deactivates.\n[/list]");

        var state = Assert.Single(note.ElementStates);
        Assert.Equal(
            ["Each time a Survivor is hooked for the first time, gain a Token.", "Upon reaching 4 Tokens, The Entity instead blocks all Generators for 40 seconds.", "Then, this Perk deactivates."],
            state.Lines);
    }

    [Fact]
    public void Bold_subject_that_names_no_element_closes_the_previous_group()
    {
        var note = NoteSnippet.Parse(
            "[h3]Perk Updates[/h3][b]Made For This[/b]\n[list]\n[*] This perk activates while you are in the injured state. While affected by Deep Wound, you run 3% faster. (added Deep Wound condition for Haste effect)\n[/list]\n"
            + "[b]Stranger Things Perks[/b] - now that the Stranger Things DLC is available once more, the following Perks will no longer be in the Bloodweb unless you own the DLC:\n"
            + "[list]\n[*] Surge - Demogorgon perk (was Jolt)\n[*] Mindbreaker - Demogorgon Perk (was Fearmonger)\n[/list]");

        var group = Assert.Single(note.Blocks, block => block.ElementPath is [{ ElementKey: "perk:made-for-this" }]);
        Assert.Equal(2, group.Lines.Count);
        Assert.Contains(note.Blocks, block => block.Lines[0].Text.StartsWith("Stranger Things Perks", StringComparison.Ordinal) && block.ElementPath.Count == 0);
        Assert.Contains(note.Blocks, block => block.ElementPath is [{ ElementKey: "perk:surge" }]);
        Assert.Empty(note.ElementStates);
    }

    [Fact]
    public void Bold_developer_note_stays_in_its_group()
    {
        var note = NoteSnippet.Parse(
            "[h3]Perk Updates[/h3][b]Made For This[/b]\n[list]\n[*] This perk activates while you are in the injured state.\n[/list]\n"
            + "[b]Dev Note:[/b] We want Made For This to reward healing.");

        var block = Assert.Single(note.Blocks);
        Assert.True(block.Lines[^1].DevNote);
    }

    [Theory]
    [InlineData("Ultrasonic Speaker (formerly, “Ultrasonic Trap Speaker”): Decreases scan immunity duration.", "Ultrasonic Speaker: Decreases scan immunity duration.")]
    [InlineData("Survivors within 28/30/32 meters scream for 4 seconds. (Changed from PTB: removed activation timer and distance is now a tiered value)", "Survivors within 28/30/32 meters scream for 4 seconds.")]
    [InlineData("Spend all Tokens to heal yourself 100% faster. (now grants the ability to self-heal)", "Spend all Tokens to heal yourself 100% faster.")]
    [InlineData("Decreases the fog cloud's maximum size by 25% (No change).", "Decreases the fog cloud's maximum size by 25%.")]
    [InlineData("Decreases Claw Trap battery life (50%, instead of 60%).", "Decreases Claw Trap battery life (50%, instead of 60%).")]
    [InlineData("Gain a Token (now stacking) for each hook.", "Gain a Token (now stacking) for each hook.")]
    [InlineData("It damages any Survivors hit. (Survivors inflicted with Heresy are known as Heretics)", "It damages any Survivors hit. (Survivors inflicted with Heresy are known as Heretics)")]
    [InlineData("When hitting the Obsession with a basic attack or special attack, lose 2 Tokens. (adjusted damage source and tokens lost)", "When hitting the Obsession with a basic attack or special attack, lose 2 Tokens.")]
    [InlineData("Increases Rush turn rate by 33% (slightly adjusted functionality)", "Increases Rush turn rate by 33%")]
    public void Final_change_note_and_former_name_are_annotations(string text, string state)
    {
        Assert.Equal(state, DeltaMarkers.WithoutAnnotations(text));
    }

    [Fact]
    public void Rework_label_and_note_stay_out_of_the_state()
    {
        var note = NoteSnippet.Parse(
            "[h1]Survivor Perks[/h1][b]Dark Sense[/b]\n[list]\n[*] Reworked: Each time a generator is completed, Dark Sense activates. Once the aura's duration expires, Dark Sense deactivates\n"
            + "[*] Note: The effect triggers if the Killer is already within 24 meters when the perk is activated\n[/list]");

        var state = Assert.Single(note.ElementStates, state => state.ElementKey == "perk:dark-sense");
        Assert.Equal(["Each time a generator is completed, Dark Sense activates. Once the aura's duration expires, Dark Sense deactivates"], state.Lines);
        Assert.True(Assert.Single(note.Blocks).Lines[^1].DevNote);
    }

    [Fact]
    public void Line_about_the_icon_stays_out_of_the_state()
    {
        var note = NoteSnippet.Parse(
            "[h3]Survivor Perk Updates[/h3][list][*][b]Self-Preservation (Rework)[/b][list]"
            + "[*]When another Survivor is hooked, you gain Elusive for 20/25/30s.[*]The icon has been updated to reflect this change[/list][/list]");

        var state = Assert.Single(note.ElementStates, state => state.ElementKey == "perk:self-preservation");
        Assert.Equal(["When another Survivor is hooked, you gain Elusive for 20/25/30s."], state.Lines);
    }

    [Fact]
    public void Line_where_the_icon_shows_an_effect_stays_in_the_state()
    {
        const string Effect = "Spine Chill's icon indicates the strength of the Killer's Terror Radius.";
        var note = NoteSnippet.Parse(
            "[h3]Survivor Perk Updates[/h3][list][*][b]Spine Chill (Rework)[/b][list]"
            + $"[*]Get notified when the Killer is within a 36-meter range.[*]{Effect}[/list][/list]");

        Assert.Contains(Effect, Assert.Single(note.ElementStates, state => state.ElementKey == "perk:spine-chill").Lines);
    }

    [Fact]
    public void Removed_effect_stays_out_of_the_state()
    {
        var note = NoteSnippet.Parse(
            "[h3]Killer Perk Updates[/h3]\n[list]\n[*] [b]Blood Echo:[/b]\nWhen hooking a Survivor, all injured Survivors suffer from Hemorrhage and Exhaustion for 20/25/30 seconds. (was 45 seconds)\n"
            + "[i]Blood Echo has a cooldown of 80/70/60 seconds. (REMOVED)[/i]\n[/list]");

        var state = Assert.Single(note.ElementStates);
        Assert.Equal(["When hooking a Survivor, all injured Survivors suffer from Hemorrhage and Exhaustion for 20/25/30 seconds."], state.Lines);
    }

    [Fact]
    public void Fully_marked_block_needs_a_known_state_it_covers()
    {
        const string Content = "[h3]Survivor Perk Updates[/h3][list][*] [b]Chemical Trap[/b]\nActivates after completing a total of 20% worth of repair progress on generators. (was 50%)\n"
            + "Stays active for 40/50/60 seconds. (was 100/110/120 seconds)\n[/list]";

        Assert.Empty(NoteSnippet.Parse(Content).ElementStates);
        Assert.Empty(NoteSnippet.Parse(Content, new Dictionary<string, int> { ["perk:chemical-trap"] = 4 }).ElementStates);
        var state = Assert.Single(NoteSnippet.Parse(Content, new Dictionary<string, int> { ["perk:chemical-trap"] = 2 }).ElementStates);
        Assert.Equal(["Activates after completing a total of 20% worth of repair progress on generators.", "Stays active for 40/50/60 seconds."], state.Lines);
    }

    [Fact]
    public void Fully_marked_restatement_becomes_the_current_state()
    {
        var state = Assert.Single(FixtureArchive.Parsed("10.3.0-live").ElementStates, state => state.ElementKey == "perk:dark-arrogance");

        Assert.Equal(
            ["You basic-vault Windows 15% faster.", "Your successful basic-attack cooldown is 13/14/15% shorter.", "Whenever you are blinded or Pallet-stunned the duration is 15% longer."],
            state.Lines);
    }

    [Fact]
    public void Unmarked_full_rewrite_is_a_state()
    {
        var state = Assert.Single(FixtureArchive.Parsed("6.7.0-live").ElementStates, state => state.ElementKey == "perk:dead-hard");

        var line = Assert.Single(state.Lines);
        Assert.StartsWith("Dead hard activates after you are unhooked or unhook yourself.", line, StringComparison.Ordinal);
        Assert.EndsWith("Dead Hard then deactivates.", line, StringComparison.Ordinal);
    }

    [Fact]
    public void Unmarked_lines_that_talk_about_the_change_are_not_a_state()
    {
        var note = NoteSnippet.Parse("[h2]Perk Updates[/h2][b]Saboteur[/b]\n[list]\n[*] Scourge Hooks now have a yellow aura when a Survivor is being carried\n[/list]");

        Assert.Empty(note.ElementStates);
    }

    [Fact]
    public void Deferred_change_is_cut_from_the_state()
    {
        var state = Assert.Single(FixtureArchive.Parsed("10.0.1-live").ElementStates, state => state.ElementKey == "perk:cross-examination");

        var line = Assert.Single(state.Lines);
        Assert.StartsWith("While in the Killer's Terror Radius, the Killer leaves Light Marks", line, StringComparison.Ordinal);
    }

    [Fact]
    public void Rarity_before_an_add_on_name_is_not_the_add_on()
    {
        var note = NoteSnippet.Parse(
            "[h3]The Trickster's Add-ons - Updates[/h3][list][*][p]Common – Trick Pouch [/p][list][*][p]Increases maximum carried Blades by [b]8[/b]. [i](was 4).[/i][/p][/*]"
            + "[*][p]Start the Trial with [b]8[/b] extra Blades. [i](was 4).[/i][/p][/*][/list][/*][/list]",
            new Dictionary<string, int> { ["addon:trick-pouch"] = 1 });

        var block = Assert.Single(note.Blocks);
        Assert.Equal("addon:trick-pouch", block.ElementPath[^1].ElementKey);
        Assert.Equal(["Increases maximum carried Blades by 8.", "Start the Trial with 8 extra Blades."], Assert.Single(note.ElementStates).Lines);
    }

    [Fact]
    public void Every_full_text_block_carries_exactly_one_state()
    {
        foreach (var fixture in SteamFixtures.All)
        {
            var note = FixtureArchive.Parsed(fixture);
            Assert.Equal(
                note.Blocks.Where(block => block.FullText).Select(block => block.Ordinal),
                note.ElementStates.Select(state => state.BlockOrdinal));
        }
    }
}
