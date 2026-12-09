namespace DbdPatchRecap.Ingestion.Model;

/// <summary>Référentiel tel qu'en base (amorcé et découvert), pour le rattachement des lignes.</summary>
public sealed record CatalogSnapshot(IReadOnlyList<CatalogEntry> Elements);
