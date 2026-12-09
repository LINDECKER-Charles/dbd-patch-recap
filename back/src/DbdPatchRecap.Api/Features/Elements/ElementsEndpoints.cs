using DbdPatchRecap.Api.Common;
using DbdPatchRecap.Api.Common.Caching;
using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DbdPatchRecap.Api.Features.Elements;

/// <summary>GET /api/elements, /api/elements/{kind}/{slug}, /api/elements/{kind}/{slug}/net (docs/api.md).</summary>
internal static class ElementsEndpoints
{
    private const string NetSuffix = "/net";

    public static RouteGroupBuilder MapElements(this RouteGroupBuilder api)
    {
        var elements = api.MapGroup("/elements").WithTags("Elements");
        elements.MapRead(string.Empty, ListAsync).WithName("ListElements").WithConditionalRead();
        elements.MapRead("/{kind}/{slug}", GetAsync).WithName("GetElement").WithConditionalRead();
        elements.MapRead("/{kind}/{slug}" + NetSuffix, GetNetAsync).WithName("GetElementNetState").WithConditionalRead(IntervalRequest.TodayWhenOpenEnded);
        return api;
    }

    private static async Task<IResult> ListAsync(HttpContext context, ReadContext read, CancellationToken cancellationToken)
    {
        ElementKind? kind = null;
        if (!QueryValues.TryGetSingle(context.Request.Query, "kind", out var kindText))
        {
            return ApiProblems.BadRequest(ApiErrorCodes.InvalidQuery, "kind se donne une seule fois.");
        }

        if (kindText is not null)
        {
            if (!EnumText.TryParse<ElementKind>(kindText, out var parsed))
            {
                return ApiProblems.BadRequest(ApiErrorCodes.InvalidQuery, $"Type d'élément inconnu : '{kindText}'.");
            }

            kind = parsed;
        }

        var reference = await read.ReferenceAsync(cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok(new ElementListDto(
            [.. reference.ElementsById.Values
                .Where(element => kind is null || element.Kind == kind)
                .OrderBy(element => element.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(element => element.Key, StringComparer.Ordinal)
                .Select(element => element.Ref)]));
    }

    private static async Task<IResult> GetAsync(
        HttpContext context,
        string kind,
        string slug,
        ReadContext read,
        ElementLocator locator,
        ElementDetailService details,
        CancellationToken cancellationToken)
    {
        var reference = await read.ReferenceAsync(cancellationToken).ConfigureAwait(false);
        var lookup = await locator.FindAsync(kind, slug, reference, cancellationToken).ConfigureAwait(false);
        return lookup switch
        {
            { Element: { } element } => TypedResults.Ok(await details.BuildAsync(element, reference, cancellationToken).ConfigureAwait(false)),
            { CurrentSlug: { } current } => RedirectTo(context, kind, current, string.Empty),
            _ => ApiProblems.NotFound("Élément inconnu."),
        };
    }

    private static async Task<IResult> GetNetAsync(
        HttpContext context,
        string kind,
        string slug,
        ReadContext read,
        ElementLocator locator,
        NetStateService net,
        CancellationToken cancellationToken)
    {
        if (IntervalRequest.TryParse(context.Request.Query, out var request) is { } invalid)
        {
            return invalid;
        }

        var reference = await read.ReferenceAsync(cancellationToken).ConfigureAwait(false);
        var lookup = await locator.FindAsync(kind, slug, reference, cancellationToken).ConfigureAwait(false);
        if (lookup.CurrentSlug is { } current)
        {
            return RedirectTo(context, kind, current, NetSuffix);
        }

        if (lookup.Element is not { } element)
        {
            return ApiProblems.NotFound("Élément inconnu.");
        }

        if (ResolvedInterval.TryResolve(request, reference, read.Today, out var interval) is { } unresolved)
        {
            return unresolved;
        }

        return TypedResults.Ok(await net.BuildAsync(element, interval, reference, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Ancien slug : 301 vers le slug courant, paramètres de requête conservés.</summary>
    private static RedirectHttpResult RedirectTo(HttpContext context, string kind, string currentSlug, string suffix)
    {
        var request = context.Request;
        var location = $"{request.PathBase}/api/elements/{Uri.EscapeDataString(kind.ToLowerInvariant())}/{Uri.EscapeDataString(currentSlug)}{suffix}{request.QueryString}";
        return TypedResults.Redirect(location, permanent: true);
    }
}
