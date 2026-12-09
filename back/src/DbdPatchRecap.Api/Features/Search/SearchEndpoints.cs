using System.Diagnostics.CodeAnalysis;
using DbdPatchRecap.Api.Common;
using DbdPatchRecap.Api.Common.Caching;
using DbdPatchRecap.Api.Features.Shared;

namespace DbdPatchRecap.Api.Features.Search;

/// <summary>GET /api/search (docs/api.md).</summary>
internal static class SearchEndpoints
{
    public const int MinQueryLength = 2;
    public const int MaxQueryLength = 100;
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;

    public static RouteGroupBuilder MapSearch(this RouteGroupBuilder api)
    {
        api.MapRead("/search", GetAsync).WithTags("Search").WithName("Search").WithConditionalRead();
        return api;
    }

    private static async Task<IResult> GetAsync(HttpContext context, ReadContext read, SearchService search, CancellationToken cancellationToken)
    {
        var parameters = context.Request.Query;
        if (!QueryValues.TryGetSingle(parameters, "q", out var query) || !IsValidQuery(query))
        {
            return ApiProblems.BadRequest(ApiErrorCodes.InvalidQuery, $"q compte de {MinQueryLength} à {MaxQueryLength} caractères, sans caractère de contrôle.");
        }

        if (!QueryValues.TryGetSingle(parameters, "limit", out var limitText) || !QueryValues.TryParseInt(limitText, DefaultLimit, 1, MaxLimit, out var limit))
        {
            return ApiProblems.BadRequest(ApiErrorCodes.InvalidQuery, $"limit est un entier de 1 à {MaxLimit}.");
        }

        var reference = await read.ReferenceAsync(cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok(await search.SearchAsync(query, limit, reference, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>
    /// Longueur en caractères Unicode (un emoji compte pour un), non en unités UTF-16. Un caractère de
    /// contrôle autre qu'un blanc est refusé : PostgreSQL rejette U+0000 dans un paramètre texte.
    /// </summary>
    internal static bool IsValidQuery([NotNullWhen(true)] string? query)
    {
        if (query is null || query.Any(character => char.IsControl(character) && !char.IsWhiteSpace(character)))
        {
            return false;
        }

        var length = query.EnumerateRunes().Count();
        return length is >= MinQueryLength and <= MaxQueryLength;
    }
}
