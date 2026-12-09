namespace DbdPatchRecap.Domain.Enums;

/// <summary>Nature d'un changement. <see cref="Buff"/> et <see cref="Nerf"/> ne sont jamais déduits par l'ingestion (ADR 0004).</summary>
public enum Nature
{
    Addition,
    Buff,
    Nerf,
    Rework,
    Removal,
    Fix,
    Comfort,
    Unclassified,
}
