using DbdPatchRecap.Api.Common;
using DbdPatchRecap.Domain.Intervals;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>Paramètres d'intervalle de <c>/api/recap</c> et <c>/api/elements/{kind}/{slug}/net</c>.</summary>
internal sealed record IntervalRequest(IntervalQuery Query, bool IncludePtb)
{
    private const string From = "from";
    private const string FromVersion = "fromVersion";
    private const string To = "to";
    private const string ToVersion = "toVersion";
    private const string IncludePtbName = "includePtb";

    public static IResult? TryParse(IQueryCollection query, out IntervalRequest request)
    {
        request = null!;
        if (!QueryValues.TryGetSingle(query, From, out var from)
            || !QueryValues.TryGetSingle(query, FromVersion, out var fromVersion)
            || !QueryValues.TryGetSingle(query, To, out var to)
            || !QueryValues.TryGetSingle(query, ToVersion, out var toVersion))
        {
            return ApiProblems.BadRequest(ApiErrorCodes.InvalidInterval, "Chaque borne de l'intervalle se donne une seule fois.");
        }

        if (!QueryValues.TryParseDate(from, out var fromDate) || !QueryValues.TryParseDate(to, out var toDate))
        {
            return ApiProblems.BadRequest(ApiErrorCodes.InvalidInterval, "Les dates s'écrivent AAAA-MM-JJ.");
        }

        if (!QueryValues.TryGetSingle(query, IncludePtbName, out var includePtbText)
            || !QueryValues.TryParseFlag(includePtbText, fallback: false, out var includePtb))
        {
            return ApiProblems.BadRequest(ApiErrorCodes.InvalidQuery, "includePtb vaut true ou false.");
        }

        request = new IntervalRequest(new IntervalQuery(fromDate, fromVersion, toDate, toVersion), includePtb);
        return null;
    }

    /// <summary>
    /// Discriminant d'ETag : sans fin explicite, l'intervalle s'arrête à la date du jour et la réponse
    /// change à minuit UTC même sans nouvelle donnée.
    /// </summary>
    public static ValueTask<string?> TodayWhenOpenEnded(HttpContext context, CancellationToken cancellationToken)
    {
        var query = context.Request.Query;
        var openEnded = string.IsNullOrWhiteSpace(query[To]) && string.IsNullOrWhiteSpace(query[ToVersion]);
        var today = UtcDate.Today(context.RequestServices.GetRequiredService<TimeProvider>());
        return ValueTask.FromResult(openEnded ? today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : null);
    }
}

/// <summary>Intervalle résolu en dates et patchs couverts (règle F1).</summary>
internal sealed record ResolvedInterval(DateInterval Dates, IntervalDto Dto, bool IncludePtb, IReadOnlyList<PatchEntry> Patches)
{
    public static IResult? TryResolve(IntervalRequest request, ReferenceData reference, DateOnly today, out ResolvedInterval resolved)
    {
        resolved = null!;
        var resolution = RecapIntervalRule.Resolve(request.Query, reference.LiveDateOf, today);
        if (!resolution.Succeeded)
        {
            var code = resolution.Error == IntervalError.UnknownVersion ? ApiErrorCodes.UnknownVersion : ApiErrorCodes.InvalidInterval;
            return ApiProblems.BadRequest(code, resolution.Detail ?? "Intervalle invalide.");
        }

        var dates = resolution.Interval;
        var latest = reference.LatestLive;
        var dto = new IntervalDto(
            dates.From,
            dates.To,
            resolution.FromVersion?.ToString(),
            resolution.ToVersion?.ToString(),
            latest is null || dates.To >= latest.ReleasedOn);
        resolved = new ResolvedInterval(dates, dto, request.IncludePtb, reference.PatchesIn(dates, request.IncludePtb));
        return null;
    }
}
