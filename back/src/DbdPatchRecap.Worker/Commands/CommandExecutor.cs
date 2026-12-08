using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Infrastructure.Catalog;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Runs;
using DbdPatchRecap.Worker.Services;

namespace DbdPatchRecap.Worker.Commands;

/// <summary>Exécute une commande d'écriture dans sa propre portée, journalisée dans <c>ingestion_runs</c>.</summary>
internal sealed class CommandExecutor(IServiceScopeFactory scopes, ILogger<CommandExecutor> logger)
{
    public async Task<ExitCode> ExecuteAsync(WorkerCommand command, string? filePath, CancellationToken cancellationToken)
    {
        var name = EnumText.ToText(command);
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;

        Func<RunTally, CancellationToken, Task>? work = command switch
        {
            WorkerCommand.SeedCatalog => (tally, token) => SeedCatalogAsync(services.GetRequiredService<CatalogSeeder>(), tally, token),
            WorkerCommand.IngestOnce => Pipeline(services, pipeline => pipeline.CollectAsync),
            WorkerCommand.ImportFile => Pipeline(services, pipeline => (tally, token) => pipeline.ImportFileAsync(filePath!, tally, token)),
            WorkerCommand.Reparse => Pipeline(services, pipeline => pipeline.ReparseAsync),
            WorkerCommand.Run => throw new ArgumentOutOfRangeException(nameof(command), command, "run n'est pas une commande ponctuelle."),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, null),
        };

        if (work is null)
        {
            WorkerLog.PipelineMissing(logger, name);
            return ExitCode.Unavailable;
        }

        try
        {
            var tally = await services.GetRequiredService<RunJournal>()
                .ExecuteAsync(KindOf(command), work, cancellationToken)
                .ConfigureAwait(false);
            WorkerLog.CommandCompleted(logger, name, tally.Fetched, tally.NewNotes, tally.ParsedNotes);
            return ExitCode.Success;
        }
        catch (Exception exception)
        {
            WorkerLog.CommandFailed(logger, exception, name);
            return ExitCode.Failure;
        }
    }

    /// <summary>
    /// Clôt les exécutions qu'un arrêt brutal a laissées ouvertes. Réservé au démarrage du service : une commande
    /// ponctuelle lancée à côté tourne peut-être encore. Un échec est journalisé sans arrêter le service.
    /// </summary>
    public async Task CloseInterruptedRunsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var closed = await scope.ServiceProvider.GetRequiredService<IIngestionStore>().CloseInterruptedRunsAsync(cancellationToken).ConfigureAwait(false);
            if (closed > 0)
            {
                WorkerLog.InterruptedRunsClosed(logger, closed);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            WorkerLog.InterruptedRunsNotClosed(logger, exception);
        }
    }

    // Le pipeline appartient au module d'ingestion : tant qu'il n'est pas enregistré, la commande échoue franchement.
    private static Func<RunTally, CancellationToken, Task>? Pipeline(
        IServiceProvider services,
        Func<IIngestionPipeline, Func<RunTally, CancellationToken, Task>> select) =>
        services.GetService<IIngestionPipeline>() is { } pipeline ? select(pipeline) : null;

    private async Task SeedCatalogAsync(CatalogSeeder seeder, RunTally tally, CancellationToken cancellationToken)
    {
        var report = await seeder.SeedAsync(cancellationToken).ConfigureAwait(false);
        if (report.ChangedData)
        {
            tally.MarkDataChanged();
        }

        WorkerLog.CatalogSeeded(logger, report.Elements, report.Inserted, report.Updated, report.Promoted, report.AliasesAdded);
    }

    private static IngestionRunKind KindOf(WorkerCommand command) =>
        command switch
        {
            WorkerCommand.SeedCatalog => IngestionRunKind.SeedCatalog,
            WorkerCommand.IngestOnce => IngestionRunKind.Collect,
            WorkerCommand.ImportFile => IngestionRunKind.ImportFile,
            WorkerCommand.Reparse => IngestionRunKind.Reparse,
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, null),
        };
}
