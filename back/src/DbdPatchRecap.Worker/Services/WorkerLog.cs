namespace DbdPatchRecap.Worker.Services;

internal static partial class WorkerLog
{
    [LoggerMessage(EventId = 3000, Level = LogLevel.Information, Message = "Base de données joignable.")]
    public static partial void DatabaseReady(ILogger logger);

    [LoggerMessage(EventId = 3001, Level = LogLevel.Warning, Message = "Base injoignable (tentative {Attempt}), nouvel essai dans {DelaySeconds} s.")]
    public static partial void DatabaseUnavailable(ILogger logger, int attempt, int delaySeconds);

    [LoggerMessage(EventId = 3010, Level = LogLevel.Warning, Message = "Battement désactivé : Worker:HeartbeatPath est vide.")]
    public static partial void HeartbeatDisabled(ILogger logger);

    [LoggerMessage(EventId = 3011, Level = LogLevel.Warning, Message = "Battement impossible à écrire dans {Path}.")]
    public static partial void HeartbeatFailed(ILogger logger, Exception exception, string path);

    [LoggerMessage(EventId = 3020, Level = LogLevel.Information, Message = "Référentiel : {Elements} éléments, {Inserted} ajoutés, {Updated} mis à jour dont {Promoted} découverts promus, {Aliases} alias ajoutés.")]
    public static partial void CatalogSeeded(ILogger logger, int elements, int inserted, int updated, int promoted, int aliases);

    [LoggerMessage(EventId = 3021, Level = LogLevel.Warning, Message = "{Count} exécution(s) interrompue(s) par un arrêt brutal closes en échec.")]
    public static partial void InterruptedRunsClosed(ILogger logger, int count);

    [LoggerMessage(EventId = 3022, Level = LogLevel.Error, Message = "Impossible de clore les exécutions interrompues.")]
    public static partial void InterruptedRunsNotClosed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 3030, Level = LogLevel.Information, Message = "{Command} terminée : {Fetched} reçues, {NewNotes} archivées, {ParsedNotes} analysées.")]
    public static partial void CommandCompleted(ILogger logger, string command, int fetched, int newNotes, int parsedNotes);

    [LoggerMessage(EventId = 3031, Level = LogLevel.Error, Message = "{Command} a échoué.")]
    public static partial void CommandFailed(ILogger logger, Exception exception, string command);

    [LoggerMessage(EventId = 3032, Level = LogLevel.Error, Message = "{Command} indisponible : aucun pipeline d'ingestion n'est enregistré dans le worker.")]
    public static partial void PipelineMissing(ILogger logger, string command);
}
