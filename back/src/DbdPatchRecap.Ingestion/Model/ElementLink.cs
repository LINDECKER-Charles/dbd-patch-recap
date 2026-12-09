namespace DbdPatchRecap.Ingestion.Model;

/// <summary>Rattachement d'un bloc à un élément ; la position est le rang dans la liste qui le porte.</summary>
/// <param name="ElementKey">Clé <c>{kind}:{slug}</c> d'un élément du référentiel ou découvert par la même note.</param>
/// <param name="Rule">Règle de rattachement qui a décidé (audit).</param>
public sealed record ElementLink(string ElementKey, string Rule);
