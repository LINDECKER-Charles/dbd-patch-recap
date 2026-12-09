using DbdPatchRecap.Api.Features.Recap;
using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;

namespace DbdPatchRecap.Api.Tests.Unit;

public sealed class RecapAssemblerTests
{
    private static readonly PatchRefDto Patch1 = new("10.1.0", "10.1.0", Channel.Live, PatchType.MidChapter, null, new DateOnly(2026, 9, 2));
    private static readonly PatchRefDto Patch2 = new("10.2.0", "10.2.0", Channel.Live, PatchType.Chapter, "Ashen Requiem", new DateOnly(2026, 10, 6));
    private static readonly PatchRefDto Patch3 = new("10.2.1", "10.2.1", Channel.Live, PatchType.Bugfix, null, new DateOnly(2026, 10, 20));

    private static readonly ElementRefDto Meg = Element("meg-thomas", ElementKind.Survivor, "Meg Thomas", Role.Survivor);
    private static readonly ElementRefDto SprintBurst = Element("sprint-burst", ElementKind.Perk, "Sprint Burst", Role.Survivor);
    private static readonly ElementRefDto Killer = Element("the-executioner", ElementKind.Killer, "The Executioner", Role.Killer);
    private static readonly ElementRefDto Map = Element("coldwind-farm", ElementKind.Map, "Coldwind Farm", null);

    private static readonly ElementRefDto[] Catalog = [Meg, SprintBurst, Killer, Map];

    [Fact]
    public void An_element_changed_in_three_patches_is_one_item_with_three_ordered_steps()
    {
        var content = Assemble(
            [
                Change(Patch1, 1, [Meg, SprintBurst], Nature.Rework),
                Change(Patch2, 2, [SprintBurst], Nature.Unclassified),
                Change(Patch2, 3, [Meg, SprintBurst], Nature.Unclassified),
                Change(Patch3, 4, [Meg, SprintBurst], Nature.Removal),
            ]);

        var item = Assert.Single(content.Items);
        Assert.Equal("perk:sprint-burst", item.Key);
        Assert.Equal(["10.1.0", "10.2.0", "10.2.1"], item.Steps.Select(step => step.Patch.Id));
        Assert.Equal(2, item.Steps[1].Blocks.Count);
        Assert.Equal([Nature.Rework, Nature.Unclassified, Nature.Removal], item.Natures);
        Assert.Equal(Role.Survivor, item.Role);
        Assert.Equal(4, content.Changes);
        Assert.Equal(1, content.Elements);
        Assert.Equal(1, content.Perks);
    }

    [Fact]
    public void The_most_precise_element_of_the_path_owns_the_block()
    {
        var content = Assemble([Change(Patch1, 1, [Meg, SprintBurst], Nature.Unclassified), Change(Patch1, 2, [Meg], Nature.Unclassified)]);

        Assert.Equal(["perk:sprint-burst", "survivor:meg-thomas"], content.Items.Select(item => item.Key).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(BlockRole.Bugfix)]
    [InlineData(BlockRole.PtbDelta)]
    [InlineData(BlockRole.PtbFix)]
    [InlineData(BlockRole.KnownIssue)]
    [InlineData(BlockRole.Meta)]
    public void Roles_other_than_change_are_left_out(BlockRole role)
    {
        var content = Assemble([Block(Patch1, 1, role, Category.Perks, null, [SprintBurst], [], Nature.Unclassified)]);

        Assert.Empty(content.Items);
        Assert.Equal(0, content.Changes);
    }

    [Fact]
    public void A_new_element_is_new_content_whatever_its_blocks_and_new_elements_keep_their_order()
    {
        var content = Assemble(
            [
                Block(Patch1, 1, BlockRole.Change, Category.Killers, null, [Killer], [], Nature.Addition),
                Block(Patch1, 2, BlockRole.Change, Category.Other, null, [SprintBurst], [], Nature.Unclassified),
                Block(Patch2, 3, BlockRole.Change, Category.Perks, null, [SprintBurst], [], Nature.Unclassified),
            ],
            [Killer, Meg]);

        Assert.Equal([("killer:the-executioner", Category.NewContent, true), ("perk:sprint-burst", Category.Perks, false)], content.Items.Select(item => (item.Key, item.Category, item.IsNew)));
        Assert.Equal([Category.NewContent, Category.Killers], content.Items[0].Categories);
        Assert.Equal([Killer, Meg], content.NewElements);
    }

    [Fact]
    public void F4_a_killer_keeps_the_killers_category_when_its_latest_blocks_are_add_ons()
    {
        var content = Assemble(
            [
                Block(Patch1, 1, BlockRole.Change, Category.Killers, null, [Killer], [], Nature.Unclassified),
                Block(Patch1, 2, BlockRole.Change, Category.Addons, null, [Killer], [], Nature.Unclassified),
                Block(Patch1, 3, BlockRole.Change, Category.Addons, null, [Killer], [], Nature.Unclassified),
            ]);

        var item = Assert.Single(content.Items);
        Assert.Equal(Category.Killers, item.Category);
        Assert.Equal([Category.Killers, Category.Addons], item.Categories);
    }

    [Theory]
    [InlineData(ElementKind.Power, Category.Killers)]
    [InlineData(ElementKind.Survivor, Category.Survivors)]
    [InlineData(ElementKind.Addon, Category.Addons)]
    [InlineData(ElementKind.Item, Category.Items)]
    [InlineData(ElementKind.Offering, Category.Offerings)]
    [InlineData(ElementKind.Map, Category.Maps)]
    [InlineData(ElementKind.Realm, Category.Maps)]
    public void The_element_kind_decides_the_category(ElementKind kind, Category expected)
    {
        var element = Element("subject", kind, "Subject", null);

        var content = Assemble([Block(Patch1, 1, BlockRole.Change, Category.Other, null, [element], [], Nature.Unclassified)]);

        Assert.Equal(expected, Assert.Single(content.Items).Category);
    }

    [Fact]
    public void Without_a_kind_category_the_most_frequent_block_category_wins_and_ties_go_to_the_latest()
    {
        var generators = Element("generators", ElementKind.System, "Generators", null);
        var lobby = Element("lobby", ElementKind.System, "Lobby", null);

        var content = Assemble(
            [
                Block(Patch1, 1, BlockRole.Change, Category.Systems, null, [generators], [], Nature.Unclassified),
                Block(Patch1, 2, BlockRole.Change, Category.Systems, null, [generators], [], Nature.Unclassified),
                Block(Patch2, 3, BlockRole.Change, Category.Ui, null, [generators], [], Nature.Unclassified),
                Block(Patch1, 4, BlockRole.Change, Category.Systems, null, [lobby], [], Nature.Unclassified),
                Block(Patch2, 5, BlockRole.Change, Category.Ui, null, [lobby], [], Nature.Unclassified),
            ]);

        Assert.Equal([("system:generators", Category.Systems), ("system:lobby", Category.Ui)], content.Items.Select(item => (item.Key, item.Category)).OrderBy(item => item.Key, StringComparer.Ordinal));
    }

    [Fact]
    public void A_block_without_element_classified_new_content_is_new()
    {
        var content = Assemble(
            [Block(Patch1, 1, BlockRole.Change, Category.NewContent, null, [], [], Nature.Addition, ["Content", "New Survivor Perks"])]);

        var item = Assert.Single(content.Items);
        Assert.True(item.IsNew);
        Assert.Equal(Category.NewContent, item.Category);
        Assert.Equal([Category.NewContent], item.Categories);
    }

    [Fact]
    public void An_element_republished_under_a_new_content_section_is_not_new_content()
    {
        var mode = Element("lights-out", ElementKind.Mode, "Lights Out", null);

        var content = Assemble(
            [
                Block(Patch1, 1, BlockRole.Change, Category.NewContent, null, [SprintBurst], [], Nature.Addition),
                Block(Patch1, 2, BlockRole.Change, Category.NewContent, null, [mode], [], Nature.Addition),
            ]);

        Assert.All(content.Items, item => Assert.False(item.IsNew));
        Assert.Equal(
            ["mode:lights-out other other", "perk:sprint-burst perks perks"],
            content.Items.Select(item => $"{item.Key} {EnumText.ToText(item.Category)} {string.Join(',', item.Categories.Select(EnumText.ToText))}").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void New_content_and_categories_hold_their_invariants_on_every_item()
    {
        var content = Assemble(
            [
                Block(Patch1, 1, BlockRole.Change, Category.NewContent, null, [Killer], [], Nature.Addition),
                Block(Patch1, 2, BlockRole.Change, Category.Addons, null, [Killer], [], Nature.Unclassified),
                Block(Patch1, 3, BlockRole.Change, Category.NewContent, null, [SprintBurst], [], Nature.Addition),
                Block(Patch1, 4, BlockRole.Change, Category.NewContent, null, [], [], Nature.Addition),
                Block(Patch1, 5, BlockRole.Change, Category.Systems, null, [], [], Nature.Unclassified),
                Block(Patch2, 6, BlockRole.Change, Category.Maps, null, [Map], [], Nature.Unclassified),
            ],
            [Killer]);

        Assert.All(content.Items, item =>
        {
            Assert.Equal(item.IsNew, item.Category == Category.NewContent);
            Assert.Equal(item.IsNew, item.Categories.Contains(Category.NewContent));
            Assert.Contains(item.Category, item.Categories);
            Assert.Equal(item.Categories.Order(), item.Categories);
        });
    }

    [Fact]
    public void Items_are_sorted_by_category_order_then_name()
    {
        var zebra = Element("zebra", ElementKind.Perk, "Zebra", null);
        var alpha = Element("alpha", ElementKind.Perk, "alpha", null);
        var content = Assemble(
            [
                Block(Patch1, 1, BlockRole.Change, Category.Maps, null, [Map], [], Nature.Unclassified),
                Block(Patch1, 2, BlockRole.Change, Category.Perks, null, [zebra], [], Nature.Unclassified),
                Block(Patch1, 3, BlockRole.Change, Category.Perks, null, [alpha], [], Nature.Unclassified),
                Block(Patch1, 4, BlockRole.Change, Category.Killers, null, [Killer], [], Nature.Unclassified),
            ]);

        Assert.Equal(["The Executioner", "alpha", "Zebra", "Coldwind Farm"], content.Items.Select(item => item.Element!.Name));
    }

    [Fact]
    public void A_block_without_element_is_keyed_by_block_and_takes_the_section_role()
    {
        var neutral = Block(Patch1, 7, BlockRole.Change, Category.Systems, null, [], [], Nature.Unclassified, ["Gameplay", "Survivor Updates"]);
        var mapItem = Block(Patch1, 8, BlockRole.Change, Category.Maps, null, [Map], [], Nature.Unclassified, ["Maps", "Killer Updates"]);

        var content = Assemble([neutral, mapItem]);

        var blockItem = content.Items.Single(item => item.Element is null);
        Assert.Equal("block:" + neutral.Block.Id, blockItem.Key);
        Assert.Equal(Role.Survivor, blockItem.Role);
        Assert.Equal(Role.Killer, content.Items.Single(item => item.Element is not null).Role);
        Assert.Equal(1, content.Elements);
    }

    [Fact]
    public void An_add_on_without_role_takes_the_role_of_its_survivor_item_section()
    {
        var compass = Element("gnarled-compass", ElementKind.Addon, "Gnarled Compass", null);

        var content = Assemble([Block(Patch1, 1, BlockRole.Change, Category.Addons, null, [compass], [], Nature.Unclassified, ["Content", "MAP ITEM ADD-ONS"])]);

        Assert.Equal(Role.Survivor, Assert.Single(content.Items).Role);
    }

    [Fact]
    public void An_item_owned_by_a_killer_is_shown_with_the_killers()
    {
        var toy = Owned("fly-swatter", ElementKind.Item, "Fly Swatter", Killer);

        var content = Assemble([Block(Patch1, 1, BlockRole.Change, Category.Killers, null, [Killer, toy], [], Nature.Unclassified)]);

        var item = Assert.Single(content.Items);
        Assert.Equal(Category.Killers, item.Category);
        Assert.Equal([Category.Killers], item.Categories);
    }

    [Fact]
    public void Bugfix_summaries_count_blocks_by_patch_and_topic_and_list_each_block_keys_and_topic_in_order()
    {
        var verdict = Owned("final-verdict", ElementKind.Perk, "Final Verdict", Killer);
        var content = Assemble(
            [],
            bugfixes:
            [
                Bugfix(Patch2, Category.Perks, verdict, Killer, verdict),
                Bugfix(Patch2, Category.Killers, Killer),
                Bugfix(Patch2, Category.Other),
                Bugfix(Patch3, Category.Perks, SprintBurst),
            ]);

        Assert.Equal(["10.2.0", "10.2.1"], content.Bugfixes.Select(summary => summary.Patch.Id));
        Assert.Equal([3, 1], content.Bugfixes.Select(summary => summary.Count));
        Assert.Equal(4, content.BugfixCount);
        Assert.Equal(
            [(Category.Killers, 1), (Category.Perks, 1), (Category.Other, 1)],
            content.Bugfixes[0].Topics.Select(topic => (topic.Key, topic.Count)));
        Assert.Equal(
            [["perk:final-verdict", "killer:the-executioner"], ["killer:the-executioner"], []],
            content.Bugfixes[0].Keys);
        Assert.Equal([["perk:sprint-burst"]], content.Bugfixes[1].Keys);
        Assert.Equal([Category.Perks, Category.Killers, Category.Other], content.Bugfixes[0].Categories);
        Assert.Equal([Category.Perks], content.Bugfixes[1].Categories);
        Assert.All(content.Bugfixes, summary =>
        {
            Assert.Equal(summary.Count, summary.Keys.Count);
            Assert.Equal(summary.Count, summary.Categories.Count);
            Assert.Equal(summary.Topics, BugfixTally.Topics(summary.Categories.Select(category => (category, 1))));
        });
    }

    [Fact]
    public void A_bugfix_keys_list_the_path_then_the_mentions_each_followed_by_its_owner()
    {
        var verdict = Owned("final-verdict", ElementKind.Perk, "Final Verdict", Killer);
        var block = Block(Patch1, 1, BlockRole.Bugfix, Category.Other, Category.Perks, [Meg, SprintBurst], [verdict, Map], Nature.Fix).Block;

        var bugfix = RecapBugfix.Of(block, Patch1);

        Assert.Equal(Category.Perks, bugfix.Topic);
        Assert.Equal(["survivor:meg-thomas", "perk:sprint-burst", "perk:final-verdict", "killer:the-executioner", "map:coldwind-farm"], bugfix.ElementKeys);
    }

    [Fact]
    public void A_change_is_filtered_on_its_target_and_owner_and_without_element_on_its_mentions()
    {
        var verdict = Owned("final-verdict", ElementKind.Perk, "Final Verdict", Killer);
        var targeted = Block(Patch1, 1, BlockRole.Change, Category.Perks, null, [Killer, verdict], [SprintBurst], Nature.Unclassified).Block;
        var pathless = Block(Patch1, 2, BlockRole.Change, Category.Other, null, [], [verdict, Meg], Nature.Unclassified).Block;

        Assert.Equal(["perk:final-verdict", "killer:the-executioner"], RecapAssembler.FilterKeysOf(targeted));
        Assert.Equal(["perk:final-verdict", "killer:the-executioner", "survivor:meg-thomas"], RecapAssembler.FilterKeysOf(pathless));
    }

    [Fact]
    public void Facets_count_targets_and_owners_of_changes_and_every_key_of_bugfixes()
    {
        var verdict = Owned("final-verdict", ElementKind.Perk, "Final Verdict", Killer);
        var dash = Owned("dash", ElementKind.Perk, "Dash", Meg);

        var content = Assemble(
            [
                Change(Patch1, 1, [Killer, verdict], Nature.Unclassified),
                Change(Patch1, 2, [Killer], Nature.Unclassified),
                Change(Patch2, 3, [Meg, dash], Nature.Unclassified),
                Block(Patch2, 4, BlockRole.KnownIssue, Category.Perks, null, [Meg], [], Nature.Unclassified),
            ],
            bugfixes: [Bugfix(Patch2, Category.Perks, Killer, verdict), Bugfix(Patch3, Category.Perks, dash)],
            catalog: [verdict, dash]);

        Assert.Equal(
            [("killer:the-executioner", 2, 1), ("survivor:meg-thomas", 1, 1), ("perk:dash", 1, 1), ("perk:final-verdict", 1, 1)],
            content.Facets.Select(facet => (facet.Element.Key, facet.Changes, facet.Bugfixes)));
    }

    [Fact]
    public void Facets_count_the_mentions_of_a_change_without_element_once_per_key()
    {
        var verdict = Owned("final-verdict", ElementKind.Perk, "Final Verdict", Killer);

        var content = Assemble(
            [
                Block(Patch1, 1, BlockRole.Change, Category.Other, null, [], [verdict, Killer], Nature.Unclassified),
                Block(Patch1, 2, BlockRole.Change, Category.Killers, null, [Killer], [SprintBurst], Nature.Unclassified),
            ],
            catalog: [verdict]);

        Assert.Equal(
            [("killer:the-executioner", 2, 0), ("perk:final-verdict", 1, 0)],
            content.Facets.Select(facet => (facet.Element.Key, facet.Changes, facet.Bugfixes)));
    }

    [Fact]
    public void Facets_take_owners_from_the_reference_with_their_icon()
    {
        var portrait = new ImageRefDto("/media/02-survivants/meg-thomas/portrait.png", null, null);
        var megWithPortrait = Meg with { Icon = portrait };
        var dash = Owned("dash", ElementKind.Perk, "Dash", Meg);

        var content = Assemble([Change(Patch1, 1, [dash], Nature.Unclassified)], catalog: [megWithPortrait, dash]);

        var owner = Assert.Single(content.Facets, facet => facet.Element.Kind == ElementKind.Survivor);
        Assert.Same(megWithPortrait, owner.Element);
        Assert.Equal(portrait, owner.Element.Icon);
    }

    [Fact]
    public void Facets_keep_filterable_kinds_in_display_order_then_names_without_the_article()
    {
        var realm = Element("autohaven-wreckers", ElementKind.Realm, "Autohaven Wreckers", null);
        var wreckers = Owned("azarovs-resting-place", ElementKind.Map, "Azarov's Resting Place", realm);
        var trapper = Element("the-trapper", ElementKind.Killer, "The Trapper", Role.Killer);
        var ghostFace = Element("ghost-face", ElementKind.Killer, "Ghost Face", Role.Killer);
        var elodie = Element("elodie-rakoto", ElementKind.Survivor, "Élodie Rakoto", Role.Survivor);
        var ada = Element("ada-wong", ElementKind.Survivor, "ada wong", Role.Survivor);
        var dwight = Element("dwight-fairfield", ElementKind.Survivor, "Dwight Fairfield", Role.Survivor);
        var trap = Owned("bear-trap", ElementKind.Power, "Bear Trap", trapper);
        var generators = Element("generators", ElementKind.System, "Generators", null);
        var chapter = Element("ashen-requiem", ElementKind.Chapter, "Ashen Requiem", null);
        ElementRefDto[] catalog = [realm, wreckers, trapper, ghostFace, elodie, ada, dwight, trap, generators, chapter];

        var content = Assemble(
            [.. new[] { wreckers, trap, elodie, ghostFace, dwight, generators, chapter, SprintBurst }.Select((element, index) => Change(Patch1, index, [element], Nature.Unclassified))],
            bugfixes: [Bugfix(Patch2, Category.Other, ada)],
            catalog: catalog);

        Assert.Equal(
            ["Ghost Face", "The Trapper", "ada wong", "Dwight Fairfield", "Élodie Rakoto", "Bear Trap", "Sprint Burst", "Azarov's Resting Place"],
            content.Facets.Select(facet => facet.Element.Name));
        Assert.All(content.Facets, facet => Assert.True(facet.Changes + facet.Bugfixes > 0));
    }

    /// <summary>
    /// En-tête et galerie disent le même nombre de perks touchées (constat CF2 : « 89 compétences touchées »
    /// contre « Compétences 92 », trois perks citées en exemple dans « Auras Customization » de 10.0.0).
    /// </summary>
    [Fact]
    public void Touched_perks_are_the_perk_facets_with_changes_including_a_perk_only_cited_by_a_change_without_element()
    {
        var dash = Owned("dash", ElementKind.Perk, "Dash", Meg);
        var corrupt = Element("corrupt-intervention", ElementKind.Perk, "Corrupt Intervention", Role.Killer);

        var content = Assemble(
            [
                Change(Patch1, 1, [Meg, SprintBurst], Nature.Unclassified),
                Block(Patch1, 2, BlockRole.Change, Category.Ui, null, [], [corrupt], Nature.Unclassified),
            ],
            bugfixes: [Bugfix(Patch2, Category.Perks, dash)],
            catalog: [dash, corrupt]);

        Assert.Equal(2, content.Perks);
        Assert.Equal(content.Facets.Count(facet => facet.Element.Kind == ElementKind.Perk && facet.Changes > 0), content.Perks);
        Assert.Equal(1, content.Items.Count(item => item.Element?.Kind == ElementKind.Perk));
    }

    [Fact]
    public void An_empty_interval_has_no_facet_nor_bugfix_summary()
    {
        var content = Assemble([]);

        Assert.Empty(content.Facets);
        Assert.Empty(content.Bugfixes);
        Assert.Equal(0, content.BugfixCount);
    }

    private static RecapContent Assemble(
        IReadOnlyList<RecapBlock> blocks,
        IReadOnlyList<ElementRefDto>? newElements = null,
        IReadOnlyList<RecapBugfix>? bugfixes = null,
        IEnumerable<ElementRefDto>? catalog = null)
    {
        var known = (catalog ?? []).Concat(Catalog).DistinctBy(element => element.Key).ToDictionary(element => element.Key, StringComparer.Ordinal);
        return RecapAssembler.Assemble(blocks, bugfixes ?? [], newElements ?? [], known.GetValueOrDefault);
    }

    private static RecapBugfix Bugfix(PatchRefDto patch, Category topic, params ElementRefDto[] cited) => new(patch, topic, cited);

    private static RecapBlock Change(PatchRefDto patch, int ordinal, ElementRefDto[] path, Nature nature) =>
        Block(patch, ordinal, BlockRole.Change, Category.Perks, null, path, [], nature);

    private static RecapBlock Block(
        PatchRefDto patch,
        int ordinal,
        BlockRole role,
        Category category,
        Category? topic,
        ElementRefDto[] path,
        ElementRefDto[] mentions,
        Nature nature,
        string[]? sectionPath = null) =>
        new(
            new ChangeBlockDto(
                $"123-{ordinal}",
                role,
                category,
                topic,
                [nature],
                path,
                mentions,
                false,
                [new ChangeLineDto($"Line {ordinal}", 0, LineStatus.Unknown, null, false, false)],
                new SourceRefDto(patch.Id, patch.Version, "123", sectionPath ?? [], null, SourceKind.Steam, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, false)),
            patch);

    private static ElementRefDto Element(string slug, ElementKind kind, string name, Role? role) =>
        new($"{EnumText.ToText(kind)}:{slug}", kind, slug, name, null, role, null, null);

    private static ElementRefDto Owned(string slug, ElementKind kind, string name, ElementRefDto owner) =>
        Element(slug, kind, name, owner.Role) with { Owner = new OwnerRefDto(owner.Key, owner.Kind, owner.Slug, owner.Name) };
}
