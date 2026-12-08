using DbdPatchRecap.Infrastructure.Persistence;

namespace DbdPatchRecap.Worker.Services;

/// <summary>
/// Attente de la base par tentatives, sans <c>depends_on</c> : au réveil d'une pile ou au redémarrage
/// de l'hôte, tous les services démarrent ensemble.
/// </summary>
internal sealed class DatabaseReadiness(IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<DatabaseReadiness> logger)
{
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(10);

    /// <returns>Vrai si la base répond avant épuisement des tentatives (<c>null</c> : sans limite).</returns>
    public async Task<bool> WaitAsync(int? maxAttempts, CancellationToken cancellationToken)
    {
        var delay = TimeSpan.FromSeconds(1);
        for (var attempt = 1; maxAttempts is null || attempt <= maxAttempts; attempt++)
        {
            if (await CanConnectAsync(cancellationToken).ConfigureAwait(false))
            {
                WorkerLog.DatabaseReady(logger);
                return true;
            }

            WorkerLog.DatabaseUnavailable(logger, attempt, (int)delay.TotalSeconds);
            await Task.Delay(delay, timeProvider, cancellationToken).ConfigureAwait(false);
            delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, MaxDelay.Ticks));
        }

        return false;
    }

    private async Task<bool> CanConnectAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<RecapDbContext>();
        try
        {
            return await database.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return false;
        }
    }
}
