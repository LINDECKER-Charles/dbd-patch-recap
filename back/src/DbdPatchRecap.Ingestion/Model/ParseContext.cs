using DbdPatchRecap.Ingestion.Analysis;

namespace DbdPatchRecap.Ingestion.Model;

/// <summary>Ce que l'analyse d'une note doit au reste de l'archive.</summary>
/// <param name="Catalog">Référentiel, éléments découverts dans toute l'archive compris.</param>
/// <param name="Class">Classe de l'annonce d'après son titre.</param>
/// <param name="Patches">Patchs que la note documente, décidés sur toute l'archive ; vide : note sans rattachement.</param>
/// <param name="IntroducedElements">Éléments déjà ajoutés par un patch live antérieur (parseur-steam.md §7.4).</param>
public sealed record ParseContext(
    ElementCatalog Catalog,
    NoteClass Class,
    IReadOnlyList<ParsedPatch> Patches,
    IReadOnlySet<string> IntroducedElements)
{
    /// <summary>
    /// Nombre de lignes du dernier état complet de chaque élément publié par une note live antérieure : garde contre une
    /// liste des seules lignes changées prise pour la description entière (parseur-steam.md §8.1).
    /// </summary>
    public IReadOnlyDictionary<string, int> LiveStateLengths { get; init; } = new Dictionary<string, int>(StringComparer.Ordinal);
}
