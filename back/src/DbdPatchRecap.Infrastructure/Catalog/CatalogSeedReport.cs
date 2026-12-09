namespace DbdPatchRecap.Infrastructure.Catalog;

/// <param name="Elements">Éléments du référentiel embarqué.</param>
/// <param name="Inserted">Clés absentes de la base, créées.</param>
/// <param name="Updated">Éléments existants modifiés, formes normalisées de leurs alias et éléments promus compris.</param>
/// <param name="Promoted">Éléments découverts dont la clé est entrée au référentiel, promus (comptés aussi dans <paramref name="Updated"/>).</param>
/// <param name="AliasesAdded">Alias du référentiel et anciens noms ajoutés.</param>
public sealed record CatalogSeedReport(int Elements, int Inserted, int Updated, int Promoted, int AliasesAdded)
{
    public bool ChangedData => Inserted + Updated + Promoted + AliasesAdded > 0;
}
