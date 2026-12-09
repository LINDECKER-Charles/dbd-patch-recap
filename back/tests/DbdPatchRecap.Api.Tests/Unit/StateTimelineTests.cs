using DbdPatchRecap.Api.Features.Elements;
using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Tests.Unit;

/// <summary>Règle « texte périmé » (docs/api.md), sur le cas réel de Dark Arrogance : texte complet en 10.2.2, bloc entièrement marqué en 10.3.0.</summary>
public sealed class StateTimelineTests
{
    private static readonly PatchEntry P1022 = Patch(1, "10.2.2", 0);
    private static readonly PatchEntry P1030 = Patch(2, "10.3.0", 1);
    private static readonly PatchEntry P1031 = Patch(3, "10.3.1", 2);

    [Fact]
    public void A_later_change_targeting_the_element_supersedes_its_last_full_text()
    {
        var timeline = new StateTimeline([State(P1022, blockId: 100)], [new TargetChange(100, P1022), new TargetChange(200, P1030)]);

        Assert.Equal(new StateResolution(null, StateGap.Outdated), timeline.Latest(_ => true));
    }

    [Fact]
    public void The_window_bounds_the_superseding_changes()
    {
        var timeline = new StateTimeline([State(P1022, blockId: 100)], [new TargetChange(200, P1030)]);

        var beforeTheChange = timeline.Latest(patch => patch.Order < P1030.Order);

        Assert.Equal(P1022, beforeTheChange.State?.Patch);
        Assert.Null(beforeTheChange.Gap);
    }

    [Fact]
    public void The_carrying_block_and_other_blocks_of_the_same_patch_do_not_supersede_the_text()
    {
        var timeline = new StateTimeline([State(P1030, blockId: 200)], [new TargetChange(200, P1030), new TargetChange(201, P1030)]);

        Assert.Equal(P1030, timeline.Latest(_ => true).State?.Patch);
    }

    [Fact]
    public void An_outdated_last_text_never_falls_back_to_an_older_one()
    {
        var timeline = new StateTimeline([State(P1022, blockId: 100), State(P1030, blockId: 200)], [new TargetChange(300, P1031)]);

        Assert.Equal(new StateResolution(null, StateGap.Outdated), timeline.Latest(_ => true));
    }

    [Fact]
    public void Without_any_full_text_the_state_is_undocumented()
    {
        var timeline = new StateTimeline([], [new TargetChange(300, P1031)]);

        Assert.Equal(new StateResolution(null, StateGap.Undocumented), timeline.Latest(_ => true));
    }

    private static KnownState State(PatchEntry patch, long blockId) => new(patch, blockId, ["Dark Arrogance", "You basic-vault Windows 15% faster."]);

    private static PatchEntry Patch(long id, string version, int order) =>
        new()
        {
            Id = id,
            Slug = version,
            Version = version,
            VersionSort = id,
            Channel = Channel.Live,
            Type = PatchType.Bugfix,
            Name = null,
            ChapterNumber = null,
            ReleasedOn = new DateOnly(2026, 10, 1).AddDays(order * 14),
            Complete = true,
            Order = order,
        };
}
