using DbdPatchRecap.Domain.Versions;

namespace DbdPatchRecap.Api.Options;

/// <summary>Section <c>Coverage</c> : plancher de couverture et trous connus (ADR 0001).</summary>
internal sealed class CoverageOptions
{
    public const string SectionName = "Coverage";

    public string FloorVersion { get; set; } = "6.0.1";

    public string[] KnownGaps { get; set; } = [];

    public GameVersion Floor => GameVersion.Parse(FloorVersion);

    public IReadOnlyList<GameVersion> Gaps => [.. KnownGaps.Select(GameVersion.Parse)];

    public bool IsValid() => GameVersion.TryParse(FloorVersion, out _) && KnownGaps.All(gap => GameVersion.TryParse(gap, out _));
}
