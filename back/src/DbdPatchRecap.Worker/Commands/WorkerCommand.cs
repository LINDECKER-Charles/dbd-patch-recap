namespace DbdPatchRecap.Worker.Commands;

internal enum WorkerCommand
{
    /// <summary>Service continu : battement, référentiel, collecte périodique.</summary>
    Run,

    /// <summary>Une collecte Steam, puis sortie.</summary>
    IngestOnce,

    /// <summary>Archive et analyse une réponse GetNewsForApp enregistrée dans un fichier.</summary>
    ImportFile,

    /// <summary>Rejoue l'analyse de toute l'archive.</summary>
    Reparse,

    /// <summary>Charge le référentiel embarqué.</summary>
    SeedCatalog,
}
