using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Abstractions;

/// <summary>Chaîne collecte → archive → analyse → persistance, pilotée par le worker.</summary>
public interface IIngestionPipeline
{
    /// <summary>Collecte Steam : tout l'historique au premier passage, puis les annonces récentes.</summary>
    Task CollectAsync(RunTally tally, CancellationToken cancellationToken);

    /// <summary>Archive puis analyse une réponse <c>GetNewsForApp</c> enregistrée dans un fichier.</summary>
    Task ImportFileAsync(string path, RunTally tally, CancellationToken cancellationToken);

    /// <summary>Rejoue l'analyse de toute l'archive, sans retélécharger.</summary>
    Task ReparseAsync(RunTally tally, CancellationToken cancellationToken);
}
