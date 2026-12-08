using DbdPatchRecap.Ingestion;
using DbdPatchRecap.Worker.Commands;
using Microsoft.Extensions.Options;

namespace DbdPatchRecap.Worker.Services;

/// <summary>
/// Mode <c>run</c> : attend la base sans limite, clôt les exécutions laissées ouvertes par un arrêt brutal, charge le
/// référentiel embarqué (idempotent), puis collecte toutes les <see cref="IngestionOptions.IntervalMinutes"/>. Une
/// collecte rejoue toute l'analyse quand une annonce est nouvelle ou révisée, quand les règles ont changé de version, ou
/// quand le référentiel rechargé a changé. Un échec n'arrête pas le service.
/// </summary>
internal sealed class IngestionScheduler(
    DatabaseReadiness readiness,
    CommandExecutor executor,
    IOptions<IngestionOptions> options,
    TimeProvider timeProvider) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await readiness.WaitAsync(maxAttempts: null, stoppingToken).ConfigureAwait(false);
        await executor.CloseInterruptedRunsAsync(stoppingToken).ConfigureAwait(false);
        await executor.ExecuteAsync(WorkerCommand.SeedCatalog, null, stoppingToken).ConfigureAwait(false);

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.IntervalMinutes), timeProvider);
        do
        {
            await executor.ExecuteAsync(WorkerCommand.IngestOnce, null, stoppingToken).ConfigureAwait(false);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }
}
