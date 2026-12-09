using DbdPatchRecap.Api.Common;
using DbdPatchRecap.Api.Common.Caching;
using DbdPatchRecap.Api.Features.Shared;

namespace DbdPatchRecap.Api.Features.Recap;

/// <summary>GET /api/recap (docs/api.md, règles F1 et F2).</summary>
internal static class RecapEndpoints
{
    public static RouteGroupBuilder MapRecap(this RouteGroupBuilder api)
    {
        api.MapRead("/recap", GetAsync)
            .WithTags("Recap")
            .WithName("GetRecap")
            .WithConditionalRead(IntervalRequest.TodayWhenOpenEnded);
        return api;
    }

    private static async Task<IResult> GetAsync(HttpContext context, ReadContext read, RecapService recap, CancellationToken cancellationToken)
    {
        if (IntervalRequest.TryParse(context.Request.Query, out var request) is { } invalid)
        {
            return invalid;
        }

        var reference = await read.ReferenceAsync(cancellationToken).ConfigureAwait(false);
        if (ResolvedInterval.TryResolve(request, reference, read.Today, out var interval) is { } unresolved)
        {
            return unresolved;
        }

        return TypedResults.Ok(await recap.BuildAsync(interval, reference, cancellationToken).ConfigureAwait(false));
    }
}
