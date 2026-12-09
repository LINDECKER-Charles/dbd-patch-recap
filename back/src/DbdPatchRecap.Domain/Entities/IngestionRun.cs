using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Domain.Entities;

/// <summary>
/// Journal d'une exécution qui écrit en base. Le plus grand <see cref="Id"/> dont
/// <see cref="ChangedData"/> est vrai est la version des données (ETag de l'API).
/// </summary>
public class IngestionRun
{
    public long Id { get; set; }

    public IngestionRunKind Kind { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public IngestionRunStatus Status { get; set; }

    public int Fetched { get; set; }

    public int NewNotes { get; set; }

    public int ParsedNotes { get; set; }

    /// <summary>L'exécution a modifié des données visibles de l'API, même si elle a échoué ensuite.</summary>
    public bool ChangedData { get; set; }

    public string? Error { get; set; }
}
