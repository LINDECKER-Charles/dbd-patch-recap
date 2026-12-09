using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;

namespace DbdPatchRecap.Ingestion.Tests.Domain;

/// <summary>Valeurs figées par docs/api.md : toute dérive casse la base et le contrat du front.</summary>
public sealed class EnumTextTests
{
    [Fact]
    public void Contract_enumerations_keep_their_published_values()
    {
        Assert.Equal(["killer", "survivor"], EnumText.Values<Role>());
        Assert.Equal(["live", "ptb"], EnumText.Values<Channel>());
        Assert.Equal(["chapter", "mid-chapter", "ptb", "hotfix", "bugfix", "backend"], EnumText.Values<PatchType>());
        Assert.Equal(["addition", "buff", "nerf", "rework", "removal", "fix", "comfort", "unclassified"], EnumText.Values<Nature>());
        Assert.Equal(
            ["killer", "power", "survivor", "perk", "addon", "item", "offering", "map", "realm", "chapter", "mode", "system"],
            EnumText.Values<ElementKind>());
        Assert.Equal(
            ["new-content", "killers", "survivors", "perks", "addons", "items", "offerings", "maps", "systems", "ui", "events", "other"],
            EnumText.Values<Category>());
        Assert.Equal(["change", "bugfix", "ptb-delta", "ptb-fix", "known-issue", "meta"], EnumText.Values<BlockRole>());
        Assert.Equal(["delta", "context", "unknown"], EnumText.Values<LineStatus>());
        Assert.Equal(["main", "hotfix", "ptb-to-live", "release-info"], EnumText.Values<NoteKind>());
    }

    [Fact]
    public void Storage_enumerations_keep_their_values()
    {
        Assert.Equal(["steam"], EnumText.Values<SourceKind>());
        Assert.Equal(["catalog", "discovered"], EnumText.Values<ElementOrigin>());
        Assert.Equal(["path", "mention"], EnumText.Values<ElementLinkKind>());
        Assert.Equal(["collect", "import-file", "reparse", "seed-catalog"], EnumText.Values<IngestionRunKind>());
        Assert.Equal(["running", "ok", "failed"], EnumText.Values<IngestionRunStatus>());
    }

    [Fact]
    public void Text_round_trips_and_is_case_sensitive()
    {
        Assert.Equal(PatchType.MidChapter, EnumText.Parse<PatchType>("mid-chapter"));
        Assert.Equal("ptb-to-live", EnumText.ToText(NoteKind.PtbToLive));
        Assert.False(EnumText.TryParse<PatchType>("MidChapter", out _));
        Assert.False(EnumText.TryParse<PatchType>("Mid-Chapter", out _));
        Assert.Throws<FormatException>(() => EnumText.Parse<Category>("nouveau-contenu"));
    }
}
