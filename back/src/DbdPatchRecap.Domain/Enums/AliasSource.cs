namespace DbdPatchRecap.Domain.Enums;

public enum AliasSource
{
    /// <summary>Variante donnée par le référentiel (nom réel, nom court, nom de licence).</summary>
    Catalog,

    /// <summary>Ancien nom ou variante relevé dans les notes.</summary>
    Discovered,

    /// <summary>
    /// Nom français officiel (<see cref="Entities.Element.NameFr"/>), tenu par le référentiel pour la recherche : jamais un
    /// ancien nom, ni lu par l'analyse des notes (anglaises), ni pris pour un ancien slug.
    /// </summary>
    French,
}
