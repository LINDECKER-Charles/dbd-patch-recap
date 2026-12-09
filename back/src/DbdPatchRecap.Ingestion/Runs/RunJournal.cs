using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Runs;

/// <summary>Encadre une exécution par son entrée dans <c>ingestion_runs</c>, réussie ou non.</summary>
public sealed class RunJournal(IIngestionStore store)
{
    private const int MaxErrorLength = 2_000;

    public async Task<RunTally> ExecuteAsync(
        IngestionRunKind kind,
        Func<RunTally, CancellationToken, Task> work,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);

        var runId = await store.StartRunAsync(kind, cancellationToken).ConfigureAwait(false);
        var tally = new RunTally();
        try
        {
            await work(tally, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // Le journal doit être clos même quand l'arrêt du processus a annulé le jeton.
            await store.CompleteRunAsync(runId, tally, Describe(exception), CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        await store.CompleteRunAsync(runId, tally, null, cancellationToken).ConfigureAwait(false);
        return tally;
    }

    // Type et message seulement : la pile d'appels reste dans les journaux du processus.
    private static string Describe(Exception exception)
    {
        var text = exception is OperationCanceledException ? "Exécution annulée." : $"{exception.GetType().Name}: {exception.Message}";
        return text.Length <= MaxErrorLength ? text : text[..MaxErrorLength];
    }
}
