using DbdPatchRecap.Api.Common;
using DbdPatchRecap.Api.Common.Caching;
using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Features.Patches;

/// <summary>GET /api/patches, GET /api/patches/{id}, GET /api/patches/{id}/bugfixes (docs/api.md).</summary>
internal static class PatchesEndpoints
{
    public static RouteGroupBuilder MapPatches(this RouteGroupBuilder api)
    {
        var patches = api.MapGroup("/patches").WithTags("Patches");
        patches.MapRead(string.Empty, ListAsync).WithName("ListPatches").WithConditionalRead();
        patches.MapRead("/{id}", GetAsync).WithName("GetPatch").WithConditionalRead();
        patches.MapRead("/{id}/bugfixes", GetBugfixesAsync).WithName("GetPatchBugfixes").WithConditionalRead();
        return api;
    }

    private static async Task<IResult> ListAsync(HttpContext context, ReadContext read, CancellationToken cancellationToken)
    {
        if (!QueryValues.TryGetSingle(context.Request.Query, "includePtb", out var includePtbText)
            || !QueryValues.TryParseFlag(includePtbText, fallback: false, out var includePtb))
        {
            return ApiProblems.BadRequest(ApiErrorCodes.InvalidQuery, "includePtb vaut true ou false.");
        }

        var reference = await read.ReferenceAsync(cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok(new PatchListDto(
            [.. reference.Patches.Reverse().Where(patch => includePtb || patch.Channel == Channel.Live).Select(patch => patch.Summary)]));
    }

    private static async Task<IResult> GetAsync(string id, ReadContext read, PatchDetailService details, CancellationToken cancellationToken)
    {
        var reference = await read.ReferenceAsync(cancellationToken).ConfigureAwait(false);
        return Find(reference, id) is { } patch
            ? TypedResults.Ok(await details.BuildAsync(patch, reference, cancellationToken).ConfigureAwait(false))
            : UnknownPatch(id);
    }

    private static async Task<IResult> GetBugfixesAsync(string id, ReadContext read, PatchDetailService details, CancellationToken cancellationToken)
    {
        var reference = await read.ReferenceAsync(cancellationToken).ConfigureAwait(false);
        return Find(reference, id) is { } patch
            ? TypedResults.Ok(await details.BuildBugfixesAsync(patch, reference, cancellationToken).ConfigureAwait(false))
            : UnknownPatch(id);
    }

    private static PatchEntry? Find(ReferenceData reference, string id) => reference.PatchesBySlug.GetValueOrDefault(id.Trim().ToLowerInvariant());

    private static IResult UnknownPatch(string id) => ApiProblems.NotFound($"Patch inconnu : '{id}'.");
}
