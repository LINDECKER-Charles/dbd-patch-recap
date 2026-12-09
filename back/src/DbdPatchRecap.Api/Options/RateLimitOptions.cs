using System.ComponentModel.DataAnnotations;

namespace DbdPatchRecap.Api.Options;

/// <summary>Section <c>RateLimit</c> : fenêtre fixe par adresse cliente sur <c>/api</c>.</summary>
internal sealed class RateLimitOptions
{
    public const string SectionName = "RateLimit";

    [Range(1, 100_000)]
    public int PermitLimit { get; set; } = 120;

    [Range(1, 3_600)]
    public int WindowSeconds { get; set; } = 60;
}
