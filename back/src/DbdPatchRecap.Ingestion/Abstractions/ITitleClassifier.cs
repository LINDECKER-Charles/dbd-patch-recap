using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Abstractions;

/// <summary>Classe, versions, type et nom d'une annonce (parseur-steam.md §1).</summary>
public interface ITitleClassifier
{
    TitleClassification Classify(ArchivedNote note);
}
