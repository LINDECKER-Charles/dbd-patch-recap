using DbdPatchRecap.Api.Options;
using DbdPatchRecap.Domain.Enums;
using Microsoft.Extensions.Options;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>Plancher de couverture et trous connus (ADR 0001), confrontés aux patchs présents en base.</summary>
internal sealed class CoverageReader(IOptions<CoverageOptions> options)
{
    public CoverageDto For(ReferenceData reference)
    {
        var settings = options.Value;
        var floor = settings.Floor;
        // Sans la note du plancher en base, la première version live complète qui le suit en tient lieu.
        var floorPatch = reference.LiveByVersion(floor)
            ?? reference.Patches.FirstOrDefault(patch => patch.Channel == Channel.Live && patch.VersionSort >= floor.SortKey);
        var gaps = settings.Gaps
            .Where(gap => reference.LiveByVersion(gap) is null)
            .Order()
            .Select(gap => gap.ToString())
            .ToList();
        return new CoverageDto(floor.ToString(), floorPatch?.ReleasedOn, gaps);
    }
}
