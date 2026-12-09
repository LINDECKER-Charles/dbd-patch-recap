using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Tests.Support;

namespace DbdPatchRecap.Ingestion.Tests.Analysis;

/// <summary>
/// Éléments découverts dans les notes (docs/ingestion/referentiel.md §6) : propriétaire tiré du chemin, pas de doublon d'un
/// élément connu, renommages annoncés.
/// </summary>
public sealed class ElementDiscoveryTests
{
    [Fact]
    public void Power_items_under_a_killer_belong_to_that_killer()
    {
        var note = FixtureArchive.Parsed("10.3.0-ptb");

        var toys = note.DiscoveredElements.Where(element => element.Kind == ElementKind.Item).ToList();
        Assert.Equal(
            ["item:acid-bottle", "item:bike-horn", "item:flail", "item:flamethrower", "item:handgun"],
            toys.Select(toy => toy.Key).Order(StringComparer.Ordinal));
        Assert.All(toys, toy => Assert.Equal(("killer:the-terrifier", Role.Killer), (toy.OwnerKey, toy.Role)));
        Assert.All(
            note.Blocks.Where(block => block.ElementPath.Any(link => link.ElementKey.StartsWith("item:", StringComparison.Ordinal))),
            block => Assert.Equal(Category.Killers, block.Category));
    }

    [Fact]
    public void Special_item_of_a_killer_is_his_and_a_survivor_item_stays_a_survivor_item()
    {
        var note = NoteSnippet.Parse(
            "[h2]New Killer - The Lich[/h2][p][b]SPECIAL ITEMS: HAND & EYE OF VECNA[/b][/p]"
            + "[list][*]Hand of Vecna: When doing a Fast Locker Entry, the Survivor can see the Killer's aura.[/list]"
            + "[h2]New Survivor Item: Fog Vial[/h2][list][*]Press the Use Item button to release a cloud of fog.[/list]");

        var hand = Assert.Single(note.DiscoveredElements, element => element.Key == "item:hand-of-vecna");
        var vial = Assert.Single(note.DiscoveredElements, element => element.Key == "item:fog-vial");
        Assert.Equal(("killer:the-lich-vecna", Role.Killer), (hand.OwnerKey, hand.Role));
        Assert.Equal((null, Role.Survivor), (vial.OwnerKey, vial.Role));
    }

    [Fact]
    public void Survivor_item_add_ons_under_a_misplaced_killer_heading_have_no_owner()
    {
        var note = NoteSnippet.Parse(
            "[h2]Updated Killer: The Onryo[/h2][list][*]Increased Condemned progress.[/list]"
            + "[h3]Toolbox Add-On Updates[/h3][list][*]Brand New Part - new functionality: performing a skill check repairs instantly.[/list]");

        var part = Assert.Single(note.DiscoveredElements, element => element.Key == "addon:brand-new-part");
        Assert.Equal((null, Role.Survivor), (part.OwnerKey, part.Role));
    }

    [Theory]
    [InlineData("Med-kit Addons", "Gauze Roll")]
    [InlineData("Toolbox Addons", "Cutting Wire")]
    [InlineData("MAP ITEM ADD-ONS", "Battered Tape (Rare)")]
    [InlineData("KEY ITEM ADD-ONS", "Unique Wedding Ring (Very Rare)")]
    [InlineData("Flashlight Add-ons", "Wide Lens")]
    [InlineData("Survivor Item Add-on Updates", "Styptic Agent")]
    public void Add_on_under_a_survivor_item_heading_is_a_survivor_add_on(string label, string head)
    {
        var note = NoteSnippet.Parse($"[h2]Content[/h2][h3]{label}[/h3][list][*]{head}:[list][*]Increases the effect by 10%.[/list][/list]");

        var addon = Assert.Single(note.DiscoveredElements);
        Assert.Equal((ElementKind.Addon, null, Role.Survivor), (addon.Kind, addon.OwnerKey, addon.Role));
    }

    [Fact]
    public void Add_on_under_a_survivor_item_of_the_path_belongs_to_that_item()
    {
        var vial = new CatalogEntry("item:fog-vial", ElementKind.Item, "Fog Vial", Role.Survivor, null, ElementOrigin.Discovered, []);

        var note = NoteSnippet.Parse(
            "[h2]Content[/h2][h3]FOG VIAL ADD-ONS[/h3][list][*]Potent Extract (Visceral):[list][*]Increases the fog duration by 2 seconds.[/list][/list]",
            discovered: [vial]);

        var extract = Assert.Single(note.DiscoveredElements, element => element.Key == "addon:potent-extract");
        Assert.Equal(("item:fog-vial", Role.Survivor), (extract.OwnerKey, extract.Role));
        Assert.Equal(["item:fog-vial", "addon:potent-extract"], Assert.Single(note.Blocks).ElementPath.Select(link => link.ElementKey));
    }

    [Fact]
    public void Ownerless_add_on_without_role_takes_the_survivor_role_of_a_later_item_heading()
    {
        var outcomes = Archive(
            ("6.6.0 | Mid-Chapter", "[h2]Addons:[/h2][list][*]Gel Dressings: Increases healing speed by 10%.[/list]"),
            ("9.3.0 | Mid-Chapter", "[h2]Survivor Item Add-on Updates[/h2][list][*]Gel Dressings: Increases healing speed by 12%.[/list]"));

        var dressings = Assert.Single(outcomes.SelectMany(outcome => outcome.Parsed!.DiscoveredElements).DistinctBy(element => element.Key));
        Assert.Equal(("addon:gel-dressings", null, Role.Survivor), (dressings.Key, dressings.OwnerKey, dressings.Role));
    }

    [Fact]
    public void Quoted_family_names_one_add_on_per_variant()
    {
        var note = NoteSnippet.Parse(
            "[h2]Killer Updates[/h2][h3]The Doctor[/h3][list]"
            + "[*]\"Discipline\" - Class III:[list][*]Decreases the detonation delay of Shock Therapy by 15% (was 20%).[/list]"
            + "[*]\"Discipline\" - Carter's Notes:[list][*]Decreases the detonation delay of Shock Therapy by 20% (was 30%).[/list]"
            + "[*]\"Order\" - Class I add-on: Slightly increases the Madness inflicted by Static Blast.[/list]");

        Assert.Equal(
            [("addon:discipline-carter-s-notes", "\"Discipline\" - Carter's Notes"), ("addon:discipline-class-iii", "\"Discipline\" - Class III"), ("addon:order-class-i", "\"Order\" - Class I")],
            note.DiscoveredElements.Select(element => (element.Key, element.Name)));
        Assert.All(note.DiscoveredElements, element => Assert.Equal(("killer:the-doctor", Role.Killer), (element.OwnerKey, element.Role)));
        Assert.Equal(3, note.Blocks.Select(block => block.ElementPath[^1].ElementKey).Distinct().Count());
    }

    [Theory]
    [InlineData("\"Bad Man's\" Last Breath: Hitting a Survivor grants Undetectable.", "addon:bad-man-s-last-breath", "Bad Man's Last Breath")]
    [InlineData("\"Z\" Block: Reveals the auras of Survivors.", "addon:z-block", "Z Block")]
    [InlineData("\"Philly\": Increases the Mark duration.", "addon:philly", "Philly")]
    public void Quotes_around_part_of_an_add_on_name_are_not_stored(string line, string key, string name)
    {
        var note = NoteSnippet.Parse($"[h2]Killer Updates[/h2][h3]The Nurse Add-On Updates[/h3][list][*]{line}[/list]");

        var addon = Assert.Single(note.DiscoveredElements, element => element.Kind == ElementKind.Addon);
        Assert.Equal((key, name), (addon.Key, addon.Name));
    }

    [Theory]
    [InlineData("Original Pain (The Cenobite):")]
    [InlineData("Original Pain (Cenobite):")]
    public void Killer_after_an_add_on_head_owns_the_add_on(string head)
    {
        var note = NoteSnippet.Parse($"[h3]Killer Add-on Updates[/h3][list][*][b]{head}[/b][list][*]When a Survivor breaks free from a Possessed Chain, reveal their aura for 8 seconds (rework).[/list][/list]");

        var addon = Assert.Single(note.DiscoveredElements);
        Assert.Equal(("addon:original-pain", "Original Pain", "killer:the-cenobite", Role.Killer), (addon.Key, addon.Name, addon.OwnerKey, addon.Role));
        Assert.Equal(["addon:original-pain"], Assert.Single(note.Blocks).ElementPath.Select(link => link.ElementKey));
    }

    [Fact]
    public void Killer_after_an_add_on_head_completes_an_ownerless_add_on()
    {
        var ownerless = new CatalogEntry("addon:original-pain", ElementKind.Addon, "Original Pain", Role.Killer, null, ElementOrigin.Discovered, []);

        var note = NoteSnippet.Parse(
            "[h3]Killer Add-on Updates[/h3][list][*][b]Original Pain (The Cenobite):[/b][list][*]When a Survivor breaks free from a Possessed Chain, reveal their aura for 8 seconds (rework).[/list][/list]",
            discovered: [ownerless]);

        Assert.Equal("killer:the-cenobite", Assert.Single(note.DiscoveredElements).OwnerKey);
    }

    [Fact]
    public void Suffix_that_is_not_a_killer_gives_no_owner()
    {
        var note = NoteSnippet.Parse("[h3]Killer Add-on Updates[/h3][list][*][b]Original Pain (Rework):[/b][list][*]When a Survivor breaks free from a Possessed Chain, reveal their aura for 8 seconds.[/list][/list]");

        Assert.Null(Assert.Single(note.DiscoveredElements).OwnerKey);
    }

    [Fact]
    public void Annotated_former_name_of_an_add_on_head_becomes_its_alias()
    {
        var note = NoteSnippet.Parse(
            "[h2]Killer Updates[/h2][h3]The Knight Add-ons[/h3][list]"
            + "[*]Sharpened Mount (was Chain Mail Fragment):[list][*]Survivors hit by a Guard suffer from Hemorrhage.[/list]"
            + "[*]Iron Glove:[list][*]Increases the Guard's speed by 5% (was 3%).[/list][/list]");

        Assert.Equal([new ElementAliasSignal("addon:sharpened-mount", "Chain Mail Fragment")], note.Aliases);
        Assert.Equal(["addon:iron-glove", "addon:sharpened-mount"], note.DiscoveredElements.Where(element => element.Kind == ElementKind.Addon).Select(element => element.Key));
    }

    [Fact]
    public void Renamed_group_right_under_its_killer_is_an_add_on()
    {
        var note = NoteSnippet.Parse(
            "[h2]Killer Update - The Hillbilly[/h2][b]Counterweight (was Heavy Clutch)[/b]\n[list]\n[*] Decreases Chainsaw Sprint initial turn rate by 70%. (new functionality)\n[/list]");

        var addon = Assert.Single(note.DiscoveredElements);
        Assert.Equal(("addon:counterweight", "killer:the-hillbilly"), (addon.Key, addon.OwnerKey));
        Assert.Equal([new ElementAliasSignal("addon:counterweight", "Heavy Clutch")], note.Aliases);
    }

    [Fact]
    public void Label_after_a_renamed_group_closes_that_group()
    {
        var note = NoteSnippet.Parse(
            "[h2]Killer Update - The Hillbilly[/h2][b]Filthy Slippers (was Iridescent Brick)[/b]\n[list]\n"
            + "[*] After maintaining a Chainsaw Sprint for 2 seconds, grants Undetectable.\n[/list]\n"
            + "[b]Misc.[/b]\n[list]\n[*] Added a new loading tip regarding the Overdrive meter.\n[/list]");

        Assert.Equal(
            ["addon:filthy-slippers"],
            Assert.Single(note.Blocks, block => block.Lines[0].Text.StartsWith("Filthy Slippers", StringComparison.Ordinal)).ElementPath.Skip(1).Select(link => link.ElementKey));
        Assert.All(
            note.Blocks.Where(block => block.Lines.Any(line => line.Text.Contains("loading tip", StringComparison.Ordinal))),
            block => Assert.Equal(["killer:the-hillbilly"], block.ElementPath.Select(link => link.ElementKey)));
    }

    [Fact]
    public void Survivor_add_on_is_never_adopted_by_a_killer_of_a_later_note()
    {
        var outcomes = Archive(
            ("7.1.0 | Mid-Chapter", "[h2]Toolbox Add-On Updates[/h2][list][*]Brand New Part: Performing a skill check repairs instantly.[/list]"),
            ("7.2.0 | Mid-Chapter", "[h2]Killer Updates[/h2][h3]The Onryo Add-ons[/h3][list][*]Brand New Part: Performing a skill check repairs instantly.[/list]"));

        var part = Assert.Single(outcomes.SelectMany(outcome => outcome.Parsed!.DiscoveredElements).DistinctBy(element => element.Key));
        Assert.Equal(("addon:brand-new-part", null, Role.Survivor), (part.Key, part.OwnerKey, part.Role));
    }

    [Fact]
    public void Map_joined_to_its_realm_by_a_dash_is_not_discovered()
    {
        var note = NoteSnippet.Parse(
            "[h2]New Map: Dvarka Deepwood - Toba Landing[/h2][h3]Map[/h3]\n\nThe Landing was a promise for humanity to rebuild on a new planet.");

        Assert.Empty(note.DiscoveredElements);
    }

    [Fact]
    public void Add_on_of_a_survivor_item_cited_alone_names_no_character()
    {
        var vial = new CatalogEntry("item:fog-vial", ElementKind.Item, "Fog Vial", Role.Survivor, null, ElementOrigin.Discovered, []);
        var extract = new CatalogEntry("addon:potent-extract", ElementKind.Addon, "Potent Extract", Role.Survivor, vial.Key, ElementOrigin.Discovered, []);

        var note = NoteSnippet.Parse("[h2]Content[/h2][list][*]Potent Extract now lasts 2 seconds longer.[/list]", discovered: [vial, extract]);

        var block = Assert.Single(note.Blocks);
        Assert.DoesNotContain(block.ElementPath, link => link.ElementKey == vial.Key);
        Assert.Contains(block.Mentions, link => link.ElementKey == extract.Key);
    }

    [Theory]
    [InlineData("Sharpened Mount (was Chain Mail Fragment):", "Chain Mail Fragment", "Sharpened Mount")]
    [InlineData("High Speed Idler Screw (was Pighouse Gloves)", "Pighouse Gloves", "High Speed Idler Screw")]
    [InlineData("Decrease rarity to Common (was Rare)", null, null)]
    [InlineData("Nanomachine Gel (was Very Rare)", null, null)]
    [InlineData("Iron Glove (was 20%)", null, null)]
    [InlineData("Stunning the Killer now awards Survival points (was Boldness)", null, null)]
    [InlineData("Got 'Em now awards Deviousness points (was Brutality).", null, null)]
    public void Annotated_rename_needs_two_proper_names(string head, string? former, string? current)
    {
        var signal = ElementCandidates.AnnotatedRename(head);

        Assert.Equal((former, current), (signal?.OldName, signal?.NewName));
        Assert.True(signal is null || signal.Annotation);
    }

    [Fact]
    public void Renamed_knight_add_ons_of_8_1_0_keep_their_former_names()
    {
        var aliases = FixtureArchive.Parsed("8.1.0-live").Aliases;

        Assert.Contains(new ElementAliasSignal("addon:sharpened-mount", "Chain Mail Fragment"), aliases);
        Assert.Contains(new ElementAliasSignal("addon:jailer-s-chimes", "Lightweight Greaves"), aliases);
    }

    [Fact]
    public void Every_add_on_item_perk_or_power_discovered_in_the_fixtures_has_a_role()
    {
        var roleless = SteamFixtures.All
            .SelectMany(fixture => FixtureArchive.Parsed(fixture).DiscoveredElements)
            .Where(element => element.Kind is ElementKind.Addon or ElementKind.Item or ElementKind.Perk or ElementKind.Power && element.Role is null)
            .Select(element => element.Key)
            .Distinct();

        Assert.Empty(roleless);
    }

    [Fact]
    public void Annotated_former_name_is_not_an_alias_for_a_perk()
    {
        var note = NoteSnippet.Parse(
            "[h2]Perk Updates[/h2][list][*]Lightweight (was Light Weight):[list][*]Scratch Marks disappear 2 seconds sooner.[/list][/list]");

        Assert.Empty(note.Aliases);
    }

    [Fact]
    public void Two_names_joined_by_and_are_not_a_third_element()
    {
        var note = NoteSnippet.Parse(
            "[h2]Perk Updates[/h2][list][*]Surge and Scourge Hook: Pain Resonance: Does not create a loud noise notification anymore.[/list]");

        Assert.DoesNotContain(note.DiscoveredElements, element => element.Key == "perk:surge-and-scourge-hook");
        Assert.Empty(note.DiscoveredElements);
    }

    [Fact]
    public void Each_name_and_its_list_is_a_block_even_after_a_name_taken_for_a_label()
    {
        var note = NoteSnippet.Parse(
            "[h2]New Killer - The Good Guy[/h2][b]Perks[/b]\n"
            + "[i]Friends 'Til the End[/i]\n[list]\n[*] When you hook a Survivor that is not the Obsession, the Obsession becomes exposed.\n[/list]\n"
            + "[i]Batteries Included[/i]\n[list]\n[*] When within 12 meters of a completed generator, you have 5% Haste.\n[/list]");

        Assert.Equal(
            ["perk:friends-til-the-end", "perk:batteries-included"],
            note.Blocks.Where(block => block.ElementPath.Count > 1).Select(block => block.ElementPath[^1].ElementKey));
    }

    [Fact]
    public void Ownerless_add_on_found_later_under_its_killer_takes_that_killer()
    {
        var outcomes = Archive(
            ("5.1.0 | Mid-Chapter", "[h2]Addons:[/h2][list][*]Iridescent Photocard: When a Survivor's Laceration Meter is two or less, it fills faster.[/list]"),
            ("7.4.0 | Chucky", "[h2]Killer Updates - The Trickster[/h2][b]Trickster Add-on Updates[/b]\n[list]\n[*] [b]Iridescent Photo Card[/b]: For each consecutive Blade hit, gain Haste.\n[/list]"));

        var addon = Assert.Single(outcomes.SelectMany(outcome => outcome.Parsed!.DiscoveredElements).DistinctBy(element => element.Key));
        Assert.Equal(("addon:iridescent-photocard", "killer:the-trickster"), (addon.Key, addon.OwnerKey));
    }

    [Theory]
    [InlineData("Sole Survivor is now Down to the Last", "Sole Survivor", "Down to the Last")]
    [InlineData("Hex: Plaything is now Hex: Fortune's Fool", "Hex: Plaything", "Hex: Fortune's Fool")]
    [InlineData("Emergency Helmet Addon is now Rare instead of Uncommon rarity", null, null)]
    [InlineData("Reworked - This perk is now Scourge Hook: Monstrous Shrine", null, null)]
    [InlineData("Down to the Last \\[Sole Survivor] (Rework)", "Sole Survivor", "Down to the Last")]
    public void Rename_announcements_give_the_former_and_the_new_name(string line, string? former, string? current)
    {
        var signal = ElementCandidates.Rename(line);

        Assert.Equal((former, current), (signal?.OldName, signal?.NewName));
    }

    [Fact]
    public void Licensed_perks_renamed_in_bulk_keep_their_former_names()
    {
        var outcomes = Archive(
            ("8.4.2 | Bugfix Patch", "[h2]Perks[/h2][list][*]Fixed an issue that caused Save the Best for Last not to lose tokens.[/list]"),
            ("9.4.0 | Stranger Things Chapter 2", "[h2]Features[/h2][list][*]The following perks have become General Perks, and their names and icons have changed:"
                + "[list][*]Sole Survivor is now Down to the Last[*]Save the Best for Last is now Keep Them Waiting[/list][/list]"));

        Assert.Contains(new ElementAliasSignal("perk:down-to-the-last", "Sole Survivor"), outcomes[1].Parsed!.Aliases);
        Assert.Contains(new ElementAliasSignal("perk:keep-them-waiting", "Save the Best for Last"), outcomes[1].Parsed!.Aliases);
        Assert.Equal("perk:keep-them-waiting", Assert.Single(outcomes[0].Parsed!.Blocks).Mentions.Single().ElementKey);
    }

    [Fact]
    public void A_rename_waits_for_its_new_name_to_be_discovered_later()
    {
        var outcomes = Archive(
            ("8.4.2 | Bugfix Patch", "[h2]Survivor Perk Updates[/h2][list][*][b]Old Fancy Name:[/b] Reduced the cooldown to 40 seconds.[/list]"),
            ("9.0.2 | Bugfix Patch", "[h2]Features[/h2][list][*]The following perks have changed their names:[list][*]Old Fancy Name is now Brand Fresh Gambit[/list][/list]"),
            ("9.1.0 | The Walking Dead", "[h2]Survivor Perk Updates[/h2][list][*][b]Brand Fresh Gambit:[/b] Increased the duration to 10 seconds.[/list]"));

        Assert.Equal("perk:brand-fresh-gambit", Assert.Single(outcomes[0].Parsed!.Blocks).ElementPath[^1].ElementKey);
        Assert.Contains(new ElementAliasSignal("perk:brand-fresh-gambit", "Old Fancy Name"), outcomes[1].Parsed!.Aliases);
        Assert.DoesNotContain(outcomes.SelectMany(outcome => outcome.Parsed!.DiscoveredElements), element => element.Key == "perk:old-fancy-name");
    }

    [Fact]
    public void A_sentence_rename_never_discovers_its_new_name()
    {
        var note = NoteSnippet.Parse("[h2]Survivor Perk Updates[/h2][list][*]The Killer is now Undetectable.[/list]");

        Assert.Empty(note.DiscoveredElements);
        Assert.Empty(note.Aliases);
    }

    /// <summary>Notes live analysées comme une archive, dans l'ordre donné (un jour d'écart chacune).</summary>
    private static List<NoteOutcome> Archive(params (string Title, string Content)[] notes)
    {
        var archived = notes.Select((note, index) => new ArchivedNote(
            index + 1, SourceKind.Steam, $"{index + 1}", note.Title, null,
            DateTimeOffset.UnixEpoch.AddDays(index), DateTimeOffset.UnixEpoch.AddDays(index), note.Content, "sha", [])).ToList();
        var outcomes = new ArchiveAnalyzer(new NoteParser()).Analyze(archived, SeedCatalog.Snapshot);
        Assert.All(outcomes, outcome => Assert.Null(outcome.Error));
        return [.. archived.Select(note => outcomes.Single(outcome => outcome.Note.Id == note.Id))];
    }
}
