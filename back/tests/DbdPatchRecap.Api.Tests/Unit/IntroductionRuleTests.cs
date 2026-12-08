using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Tests.Unit;

public sealed class IntroductionRuleTests
{
    private readonly PatchEntry _older = Patch(1, "8.5.0", Channel.Live, order: 0);
    private readonly PatchEntry _ptb = Patch(2, "8.6.0", Channel.Ptb, order: 1);
    private readonly PatchEntry _chapter = Patch(3, "8.6.0", Channel.Live, order: 2);

    [Fact]
    public void A_new_killer_whose_blocks_all_end_on_its_power_is_introduced_before_its_power()
    {
        var ghoul = Element(10, ElementKind.Killer, firstSeen: _chapter);
        var power = Element(11, ElementKind.Power, firstSeen: _chapter);
        var reference = Reference([ghoul, power]);

        var introduced = IntroductionRule.Introduced(
            [Block(1, _chapter, BlockRole.Change, Nature.Addition, ghoul, power), Block(2, _chapter, BlockRole.Change, Nature.Addition, ghoul, power)],
            reference);

        Assert.Equal([10L, 11L], introduced.Select(element => element.Id));
    }

    [Fact]
    public void An_element_seen_in_an_earlier_live_patch_is_not_introduced_again()
    {
        var owner = Element(10, ElementKind.Killer, firstSeen: _older);
        var perk = Element(12, ElementKind.Perk, firstSeen: _chapter);
        var reference = Reference([owner, perk]);

        var introduced = IntroductionRule.Introduced([Block(1, _chapter, BlockRole.Change, Nature.Addition, owner, perk)], reference);

        Assert.Equal([12L], introduced.Select(element => element.Id));
    }

    [Theory]
    [InlineData(Nature.Rework, BlockRole.Change)]
    [InlineData(Nature.Addition, BlockRole.Bugfix)]
    public void Only_addition_change_blocks_introduce(Nature nature, BlockRole role)
    {
        var perk = Element(12, ElementKind.Perk, firstSeen: _chapter);

        var introduced = IntroductionRule.Introduced([Block(1, _chapter, role, nature, perk)], Reference([perk]));

        Assert.Empty(introduced);
    }

    /// <summary>
    /// Seul l'ajout placé sous un titre « New … » fait apparaître un élément. Cas réels de l'archive rejouée
    /// (parseur v5) : « Added new chase music to The Ghost Face » (5.7.2, verbe <c>added</c>), le republié
    /// « New Killer Perks » d'un correctif (<c>section_new_repeat</c>, non classé à l'ingestion).
    /// </summary>
    [Theory]
    [InlineData(BlockRole.Change, Nature.Addition, IntroductionRule.SectionNewRule, true)]
    [InlineData(BlockRole.Change, Nature.Addition, "added", false)]
    [InlineData(BlockRole.Change, Nature.Unclassified, "section_new_repeat", false)]
    [InlineData(BlockRole.Change, Nature.Rework, IntroductionRule.SectionNewRule, false)]
    [InlineData(BlockRole.PtbDelta, Nature.Addition, IntroductionRule.SectionNewRule, false)]
    public void Only_an_addition_under_a_new_title_introduces(BlockRole role, Nature nature, string rule, bool introduces) =>
        Assert.Equal(introduces, IntroductionRule.Introduces(role, [nature], [rule]));

    [Fact]
    public void An_addition_decided_by_the_line_verb_never_introduces_even_on_the_appearance_patch()
    {
        var ghostFace = Element(10, ElementKind.Killer, firstSeen: _chapter);

        var introduced = IntroductionRule.Introduced([Block(1, _chapter, BlockRole.Change, Nature.Addition, "added", ghostFace)], Reference([ghostFace]));

        Assert.Empty(introduced);
    }

    [Fact]
    public void A_ptb_appearance_never_introduces()
    {
        var perk = Element(12, ElementKind.Perk, firstSeen: _ptb);

        var introduced = IntroductionRule.Introduced([Block(1, _ptb, BlockRole.Change, Nature.Addition, perk)], Reference([perk]));

        Assert.Empty(introduced);
    }

    private ReferenceData Reference(ElementEntry[] elements) => new(1, [_older, _ptb, _chapter], elements);

    private static PatchEntry Patch(long id, string version, Channel channel, int order) =>
        new()
        {
            Id = id,
            Slug = channel == Channel.Ptb ? version + "-ptb" : version,
            Version = version,
            VersionSort = id,
            Channel = channel,
            Type = channel == Channel.Ptb ? PatchType.Ptb : PatchType.Chapter,
            Name = null,
            ChapterNumber = null,
            ReleasedOn = new DateOnly(2025, 1, 1).AddDays(order),
            Complete = true,
            Order = order,
        };

    private static ElementEntry Element(long id, ElementKind kind, PatchEntry firstSeen)
    {
        var slug = $"element-{id}";
        var key = $"{Domain.Text.EnumText.ToText(kind)}:{slug}";
        return new ElementEntry
        {
            Id = id,
            Key = key,
            Kind = kind,
            Slug = slug,
            Name = slug,
            NameFr = null,
            Role = null,
            OwnerId = null,
            ChapterNumber = null,
            Media = ElementMedia.None,
            Ref = new ElementRefDto(key, kind, slug, slug, null, null, null, null),
            FirstSeen = firstSeen,
            LiveAppearance = firstSeen.Channel == Channel.Live ? firstSeen : null,
        };
    }

    private static LoadedBlock Block(int ordinal, PatchEntry patch, BlockRole role, Nature nature, params ElementEntry[] path) =>
        Block(ordinal, patch, role, nature, IntroductionRule.SectionNewRule, path);

    private static LoadedBlock Block(int ordinal, PatchEntry patch, BlockRole role, Nature nature, string natureRule, params ElementEntry[] path) =>
        new(
            ordinal,
            patch,
            1,
            DateTimeOffset.UnixEpoch,
            ordinal,
            null,
            null,
            null,
            [.. path.Select(element => element.Id)],
            [],
            [natureRule],
            new ChangeBlockDto(
                $"1-{ordinal}",
                role,
                Category.NewContent,
                null,
                [nature],
                [.. path.Select(element => element.Ref)],
                [],
                false,
                [],
                new SourceRefDto(patch.Slug, patch.Version, "1", [], null, SourceKind.Steam, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, false)));
}
