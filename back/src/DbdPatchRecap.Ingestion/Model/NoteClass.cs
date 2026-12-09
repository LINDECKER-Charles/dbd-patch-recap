namespace DbdPatchRecap.Ingestion.Model;

/// <summary>Classe d'une annonce d'après son titre (parseur-steam.md §1.3).</summary>
public enum NoteClass
{
    Live,
    Ptb,
    PtbToLive,
    DevUpdate,
    Other,
}
