namespace DbdPatchRecap.Domain.Enums;

public enum AliasSource
{
    /// <summary>Variante donnée par le référentiel (nom réel, nom court, nom de licence).</summary>
    Catalog,

    /// <summary>Ancien nom ou variante relevé dans les notes.</summary>
    Discovered,
}
