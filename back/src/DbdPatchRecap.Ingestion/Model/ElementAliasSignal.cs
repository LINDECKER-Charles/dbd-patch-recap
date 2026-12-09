namespace DbdPatchRecap.Ingestion.Model;

/// <summary>Ancien nom d'un élément relevé dans une note live.</summary>
/// <param name="ElementKey">Élément sous son nom actuel.</param>
public sealed record ElementAliasSignal(string ElementKey, string Alias);
