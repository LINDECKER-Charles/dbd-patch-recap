namespace DbdPatchRecap.Domain.Enums;

public enum ElementOrigin
{
    /// <summary>Amorcé par <c>catalog.seed.json</c>.</summary>
    Catalog,

    /// <summary>Créé par l'ingestion à partir d'une note ; jamais écrasé par le référentiel.</summary>
    Discovered,
}
