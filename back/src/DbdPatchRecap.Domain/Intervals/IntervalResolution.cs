using DbdPatchRecap.Domain.Versions;

namespace DbdPatchRecap.Domain.Intervals;

public sealed record IntervalResolution
{
    private IntervalResolution(DateInterval interval, GameVersion? fromVersion, GameVersion? toVersion, IntervalError error, string? detail)
    {
        Interval = interval;
        FromVersion = fromVersion;
        ToVersion = toVersion;
        Error = error;
        Detail = detail;
    }

    public DateInterval Interval { get; }

    public GameVersion? FromVersion { get; }

    public GameVersion? ToVersion { get; }

    public IntervalError Error { get; }

    /// <summary>Explication en français, destinée au <c>detail</c> d'un ProblemDetails.</summary>
    public string? Detail { get; }

    public bool Succeeded => Error == IntervalError.None;

    internal static IntervalResolution Success(DateInterval interval, GameVersion? fromVersion, GameVersion? toVersion) =>
        new(interval, fromVersion, toVersion, IntervalError.None, null);

    internal static IntervalResolution Failure(IntervalError error, string detail) =>
        new(default, null, null, error, detail);
}
