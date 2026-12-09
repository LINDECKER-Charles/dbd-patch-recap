namespace DbdPatchRecap.Domain.Intervals;

/// <summary>Intervalle de dates civiles UTC, les deux bornes incluses (ADR 0002).</summary>
public readonly record struct DateInterval
{
    private DateInterval(DateOnly from, DateOnly to)
    {
        From = from;
        To = to;
    }

    public DateOnly From { get; }

    public DateOnly To { get; }

    public static DateInterval Create(DateOnly from, DateOnly to) =>
        TryCreate(from, to, out var interval)
            ? interval
            : throw new ArgumentException($"Le début ({from:yyyy-MM-dd}) suit la fin ({to:yyyy-MM-dd}).", nameof(from));

    public static bool TryCreate(DateOnly from, DateOnly to, out DateInterval interval)
    {
        interval = from <= to ? new DateInterval(from, to) : default;
        return from <= to;
    }

    public bool Contains(DateOnly date) => date >= From && date <= To;

    public bool Contains(DateTimeOffset timestamp) => Contains(UtcDate.Of(timestamp));
}
