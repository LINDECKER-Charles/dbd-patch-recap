namespace DbdPatchRecap.Domain.Intervals;

/// <summary>Date civile UTC d'un horodatage : la date d'un patch est celle de sa note principale (ADR 0002).</summary>
public static class UtcDate
{
    public static DateOnly Of(DateTimeOffset timestamp) => DateOnly.FromDateTime(timestamp.UtcDateTime);

    public static DateOnly Today(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return Of(timeProvider.GetUtcNow());
    }
}
