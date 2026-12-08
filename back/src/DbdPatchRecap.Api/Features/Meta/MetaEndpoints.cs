using System.Globalization;
using DbdPatchRecap.Api.Common;
using DbdPatchRecap.Api.Common.Caching;
using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Api.Features.Meta;

internal sealed record LastIngestionDto(DateTimeOffset At, IngestionRunStatus Status);

internal sealed record MetaDto(string ApiVersion, PatchRefDto? LatestLive, CoverageDto Coverage, LastIngestionDto? LastIngestion, bool MediaEnabled);

/// <summary>GET /api/meta (docs/api.md).</summary>
internal static class MetaEndpoints
{
    public static RouteGroupBuilder MapMeta(this RouteGroupBuilder api)
    {
        // lastIngestion avance aussi sur une exécution sans changement de données : la dernière exécution entre dans l'ETag.
        api.MapRead("/meta", GetAsync)
            .WithTags("Meta")
            .WithName("GetMeta")
            .WithConditionalRead(async (context, cancellationToken) =>
                (await LastRunAsync(context.RequestServices.GetRequiredService<RecapDbContext>(), cancellationToken).ConfigureAwait(false))?.Id
                .ToString(CultureInfo.InvariantCulture));
        return api;
    }

    private static async Task<IResult> GetAsync(
        ReadContext read,
        CoverageReader coverage,
        ImageRefFactory images,
        RecapDbContext database,
        CancellationToken cancellationToken)
    {
        var reference = await read.ReferenceAsync(cancellationToken).ConfigureAwait(false);
        var lastRun = await LastRunAsync(database, cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok(new MetaDto(
            ApiInfo.Version,
            reference.LatestLive?.Ref,
            coverage.For(reference),
            lastRun is null ? null : new LastIngestionDto(lastRun.At, lastRun.Status),
            images.Enabled));
    }

    /// <summary>Dernière exécution terminée, toutes sortes confondues.</summary>
    private static Task<LastRun?> LastRunAsync(RecapDbContext database, CancellationToken cancellationToken) =>
        database.IngestionRuns
            .AsNoTracking()
            .Where(run => run.Status != IngestionRunStatus.Running)
            .OrderByDescending(run => run.Id)
            .Select(run => new LastRun(run.Id, run.FinishedAt ?? run.StartedAt, run.Status))
            .FirstOrDefaultAsync(cancellationToken);

    private sealed record LastRun(long Id, DateTimeOffset At, IngestionRunStatus Status);
}
