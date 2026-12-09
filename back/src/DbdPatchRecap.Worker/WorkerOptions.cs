using System.ComponentModel.DataAnnotations;

namespace DbdPatchRecap.Worker;

/// <summary>Section <c>Worker</c>.</summary>
internal sealed class WorkerOptions
{
    public const string SectionName = "Worker";

    /// <summary>Fichier touché toutes les 30 s, lu par la sonde du conteneur ; vide : pas de battement.</summary>
    public string? HeartbeatPath { get; set; }

    /// <summary>Tentatives de connexion à la base avant l'échec d'une commande ponctuelle.</summary>
    [Range(1, 1_000)]
    public int DatabaseAttempts { get; set; } = 30;
}
