using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Ingestion.Model;

/// <summary>Élément cité par une note et absent du référentiel (add-on, objet, offrande, perk générique…).</summary>
/// <param name="Key">Clé <c>{kind}:{slug}</c> ; le slug suit la règle du référentiel.</param>
/// <param name="OwnerKey">
/// Propriétaire connu : killer d'un add-on ou d'un objet de pouvoir, objet de survivant d'un add-on (Fog Vial) ; sinon <c>null</c>.
/// </param>
/// <param name="Role">Rôle tiré du propriétaire ou du titre (objets de survivant, libellé killer/survivant) ; <c>null</c> sans indice.</param>
public sealed record DiscoveredElement(string Key, ElementKind Kind, string Name, Role? Role, string? OwnerKey);
