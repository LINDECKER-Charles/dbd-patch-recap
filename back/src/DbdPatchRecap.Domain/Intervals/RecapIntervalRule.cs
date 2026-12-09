using DbdPatchRecap.Domain.Versions;

namespace DbdPatchRecap.Domain.Intervals;

/// <summary>
/// Convertit les bornes demandées en intervalle de dates (ADR 0002) : exactement un début (date ou
/// version), une fin facultative (date du jour par défaut), une version valant la date UTC de
/// publication de sa note live principale.
/// </summary>
public static class RecapIntervalRule
{
    /// <param name="query">Bornes reçues.</param>
    /// <param name="liveDateOf">Date du patch live d'une version, <c>null</c> si aucun patch live ne la porte.</param>
    /// <param name="today">Date UTC du jour.</param>
    public static IntervalResolution Resolve(IntervalQuery query, Func<GameVersion, DateOnly?> liveDateOf, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(liveDateOf);

        var hasFromVersion = !string.IsNullOrWhiteSpace(query.FromVersion);
        var hasToVersion = !string.IsNullOrWhiteSpace(query.ToVersion);
        if (query.From.HasValue == hasFromVersion)
        {
            return IntervalResolution.Failure(IntervalError.InvalidInterval, "Indiquer exactement un début : from ou fromVersion.");
        }

        if (query.To.HasValue && hasToVersion)
        {
            return IntervalResolution.Failure(IntervalError.InvalidInterval, "Indiquer au plus une fin : to ou toVersion.");
        }

        var from = ResolveBound(query.From, query.FromVersion, liveDateOf);
        if (from.Error is not null)
        {
            return from.Error;
        }

        var to = query.To.HasValue || hasToVersion ? ResolveBound(query.To, query.ToVersion, liveDateOf) : new Bound(today, null, null);
        if (to.Error is not null)
        {
            return to.Error;
        }

        return DateInterval.TryCreate(from.Date, to.Date, out var interval)
            ? IntervalResolution.Success(interval, from.Version, to.Version)
            : IntervalResolution.Failure(IntervalError.InvalidInterval, "Le début de l'intervalle suit sa fin.");
    }

    private static Bound ResolveBound(DateOnly? date, string? versionText, Func<GameVersion, DateOnly?> liveDateOf)
    {
        if (date is { } value)
        {
            return new Bound(value, null, null);
        }

        if (!GameVersion.TryParse(versionText, out var version))
        {
            return Bound.Failed($"Version inconnue : '{versionText}'.");
        }

        return liveDateOf(version) is { } releasedOn
            ? new Bound(releasedOn, version, null)
            : Bound.Failed($"Aucun patch live publié pour la version {version}.");
    }

    private readonly record struct Bound(DateOnly Date, GameVersion? Version, IntervalResolution? Error)
    {
        public static Bound Failed(string detail) => new(default, null, IntervalResolution.Failure(IntervalError.UnknownVersion, detail));
    }
}
