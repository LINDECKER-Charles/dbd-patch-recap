using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Tests.Unit;

public sealed class GameIconIndexTests
{
    private const string Trapper = "killer:the-trapper";
    private const string Nurse = "killer:the-nurse";
    private const string Dracula = "killer:dracula";

    private static readonly GameIconIndex Index = new(
    [
        new GameIcon(ElementKind.Perk, "Monstrous Shrine", Role.Killer, null, "killer/iconPerks_monstrousShrine.png"),
        new GameIcon(ElementKind.Perk, "Déjà Vu", Role.Survivor, null, "survivor/iconPerks_dejaVu.png"),
        new GameIcon(ElementKind.Addon, "Bloody Coil", Role.Killer, Trapper, "trapper/iconAddon_bloodyCoil.png"),
        new GameIcon(ElementKind.Addon, "Pocket Watch", Role.Killer, Nurse, "nurse/iconAddon_PocketWatch.png"),
        new GameIcon(ElementKind.Addon, "Pocket Watch", Role.Killer, Dracula, "dark-lord/iconAddon_PocketWatch.png"),
        new GameIcon(ElementKind.Addon, "Mouldy Electrode", Role.Killer, "killer:the-doctor", "doctor/iconAddon_mouldyElectrode.png"),
        new GameIcon(ElementKind.Addon, "Anti-Haemorrhagic Syringe", Role.Survivor, null, "survivor/iconAddon_syringe.png"),
        new GameIcon(ElementKind.Addon, "Rubber Grip", Role.Survivor, null, "survivor/iconAddon_rubberGrip.png"),
        new GameIcon(ElementKind.Addon, "Rubber Grip", Role.Survivor, null, "survivor/iconAddon_rubberGripFlashlight.png"),
        new GameIcon(ElementKind.Offering, "Bloody Party Streamers", null, null, "universal/iconFavors_bloodyPartyStreamers.png"),
    ]);

    [Fact]
    public void A_name_resolves_without_accents_case_nor_perk_family()
    {
        Assert.Equal("survivor/iconPerks_dejaVu.png", Index.PathOf(ElementKind.Perk, "Deja Vu", Role.Survivor, null));
        Assert.Equal("killer/iconPerks_monstrousShrine.png", Index.PathOf(ElementKind.Perk, "Scourge Hook: Monstrous Shrine", Role.Killer, null));
    }

    [Fact]
    public void The_kind_must_match()
    {
        Assert.Null(Index.PathOf(ElementKind.Item, "Bloody Coil", Role.Killer, Trapper));
    }

    [Fact]
    public void An_addon_of_one_killer_is_told_from_the_namesake_of_another()
    {
        Assert.Equal("nurse/iconAddon_PocketWatch.png", Index.PathOf(ElementKind.Addon, "Pocket Watch", Role.Killer, Nurse));
        Assert.Equal("dark-lord/iconAddon_PocketWatch.png", Index.PathOf(ElementKind.Addon, "Pocket Watch", Role.Killer, Dracula));
    }

    [Fact]
    public void An_owner_less_namesake_with_two_files_has_no_icon()
    {
        Assert.Null(Index.PathOf(ElementKind.Addon, "Pocket Watch", Role.Killer, null));
        Assert.Null(Index.PathOf(ElementKind.Addon, "Rubber Grip", Role.Survivor, null));
    }

    [Fact]
    public void An_addon_never_takes_the_icon_of_another_killer()
    {
        Assert.Null(Index.PathOf(ElementKind.Addon, "Bloody Coil", Role.Killer, Nurse));
    }

    [Fact]
    public void A_known_role_must_agree()
    {
        Assert.Null(Index.PathOf(ElementKind.Addon, "Anti-Haemorrhagic Syringe", Role.Killer, null));
        Assert.Equal("universal/iconFavors_bloodyPartyStreamers.png", Index.PathOf(ElementKind.Offering, "Bloody Party Streamers", Role.Killer, null));
    }

    [Fact]
    public void A_close_spelling_resolves_within_the_owner_scope()
    {
        Assert.Equal("doctor/iconAddon_mouldyElectrode.png", Index.PathOf(ElementKind.Addon, "Moldy Electrode", Role.Killer, "killer:the-doctor"));
        Assert.Equal("survivor/iconAddon_syringe.png", Index.PathOf(ElementKind.Addon, "Anti-hemorrhagic Syringe", Role.Survivor, null));
        Assert.Null(Index.PathOf(ElementKind.Addon, "Moldy Electrode", Role.Killer, Trapper));
    }

    [Fact]
    public void A_perk_never_resolves_by_close_spelling()
    {
        Assert.Null(Index.PathOf(ElementKind.Perk, "Monstruous Shrine", Role.Killer, null));
    }

    [Fact]
    public void The_embedded_index_covers_the_general_perks_and_the_killer_addons()
    {
        var embedded = GameIconIndex.Load();

        Assert.True(embedded.Count > 1000, $"{embedded.Count} icônes");
        Assert.Equal("20-icones-jeu/survivor/iconPerks_darkSense.png", embedded.PathOf(ElementKind.Perk, "Dark Sense", Role.Survivor, null));
        Assert.Equal("20-icones-jeu/killer/iconPerks_BoonDestroyer.png", embedded.PathOf(ElementKind.Perk, "Shattered Hope", Role.Killer, null));
        Assert.NotNull(embedded.PathOf(ElementKind.Addon, "Jewellery Box", Role.Killer, "killer:the-shape"));
    }
}
