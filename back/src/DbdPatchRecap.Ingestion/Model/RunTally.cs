namespace DbdPatchRecap.Ingestion.Model;

/// <summary>
/// Compteurs d'une exécution, tenus au fil de l'eau : une exécution interrompue journalise ce qui a
/// déjà été validé en base, et en particulier si les données servies ont changé.
/// </summary>
public sealed class RunTally
{
    /// <summary>Annonces reçues de la source.</summary>
    public int Fetched { get; private set; }

    /// <summary>Révisions archivées (créées ou révisées).</summary>
    public int NewNotes { get; private set; }

    /// <summary>Notes dont les données dérivées ont été remplacées.</summary>
    public int ParsedNotes { get; private set; }

    /// <summary>Des données servies par l'API ont changé : la version des données avance.</summary>
    public bool ChangedData { get; private set; }

    public void AddFetched(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        Fetched += count;
    }

    public void NoteArchived() => NewNotes++;

    public void NoteParsed()
    {
        ParsedNotes++;
        ChangedData = true;
    }

    public void MarkDataChanged() => ChangedData = true;
}
