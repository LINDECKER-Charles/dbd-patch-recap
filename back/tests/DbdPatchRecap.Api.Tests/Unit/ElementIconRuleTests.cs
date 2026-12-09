using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Tests.Unit;

public sealed class ElementIconRuleTests
{
    private const string PowerIcon = "05-pouvoirs/the-trapper/bear-trap.png";
    private const string TrapperPortrait = "03-personnages/tueurs/the-trapper/portrait.png";

    private readonly List<ElementEntry> _elements = [];

    [Fact]
    public void An_element_keeps_its_own_icon_before_its_portrait()
    {
        var perk = Add(1, ElementKind.Perk, media: new ElementMedia { Icon = "04-perks/sprint-burst.png", Portrait = "ignored.png" });

        Assert.Equal("04-perks/sprint-burst.png", PathOf(perk));
    }

    [Fact]
    public void A_character_is_shown_by_its_portrait()
    {
        var killer = Add(1, ElementKind.Killer, media: new ElementMedia { Portrait = TrapperPortrait });

        Assert.Equal(TrapperPortrait, PathOf(killer));
    }

    [Theory]
    [InlineData(ElementKind.Addon)]
    [InlineData(ElementKind.Item)]
    public void A_killer_addon_or_item_borrows_the_icon_of_its_killer_power(ElementKind kind)
    {
        var killer = Add(1, ElementKind.Killer, media: new ElementMedia { Portrait = TrapperPortrait });
        Add(2, ElementKind.Power, owner: killer, media: new ElementMedia { Icon = PowerIcon });
        var addon = Add(3, kind, owner: killer);

        Assert.Equal(PowerIcon, PathOf(addon));
    }

    [Fact]
    public void A_killer_addon_falls_back_on_the_killer_portrait_when_the_power_has_no_icon()
    {
        var killer = Add(1, ElementKind.Killer, media: new ElementMedia { Portrait = TrapperPortrait });
        Add(2, ElementKind.Power, owner: killer);
        var addon = Add(3, ElementKind.Addon, owner: killer);

        Assert.Equal(TrapperPortrait, PathOf(addon));
    }

    [Fact]
    public void An_addon_borrows_only_the_own_image_of_a_non_killer_owner()
    {
        var medkit = Add(1, ElementKind.Item);
        var power = Add(2, ElementKind.Power, media: new ElementMedia { Icon = PowerIcon });

        Assert.Null(PathOf(Add(3, ElementKind.Addon, owner: medkit)));
        Assert.Equal(PowerIcon, PathOf(Add(4, ElementKind.Addon, owner: power)));
    }

    [Fact]
    public void A_map_shows_the_first_view_of_its_realm_and_a_realm_its_own()
    {
        var realm = Add(1, ElementKind.Realm, media: new ElementMedia { Views = ["06-maps/ormond/vue-01.jpg", "06-maps/ormond/vue-02.jpg"] });
        var map = Add(2, ElementKind.Map, owner: realm);

        Assert.Equal("06-maps/ormond/vue-01.jpg", PathOf(map));
        Assert.Equal("06-maps/ormond/vue-01.jpg", PathOf(realm));
    }

    [Fact]
    public void A_chapter_never_borrows_its_keyart()
    {
        var chapter = Add(1, ElementKind.Chapter, media: new ElementMedia { Keyart = "07-chapitres/46/keyart.jpg", Logo = "07-chapitres/46/logo.png" });

        Assert.Null(PathOf(chapter));
    }

    [Theory]
    [InlineData(ElementKind.Addon)]
    [InlineData(ElementKind.Map)]
    [InlineData(ElementKind.Offering)]
    [InlineData(ElementKind.Perk)]
    [InlineData(ElementKind.System)]
    public void Without_any_image_to_borrow_the_icon_is_null(ElementKind kind)
    {
        Assert.Null(PathOf(Add(1, kind)));
    }

    private string? PathOf(ElementEntry element) =>
        ElementIconRule.PathOf(
            element,
            entry => _elements.Find(candidate => candidate.Id == entry.OwnerId),
            owner => _elements.Where(candidate => candidate.OwnerId == owner.Id));

    private ElementEntry Add(long id, ElementKind kind, ElementEntry? owner = null, ElementMedia? media = null)
    {
        var slug = $"element-{id}";
        var key = $"{Domain.Text.EnumText.ToText(kind)}:{slug}";
        var element = new ElementEntry
        {
            Id = id,
            Key = key,
            Kind = kind,
            Slug = slug,
            Name = slug,
            NameFr = null,
            Role = null,
            OwnerId = owner?.Id,
            ChapterNumber = null,
            Media = media ?? ElementMedia.None,
        };
        _elements.Add(element);
        return element;
    }
}
