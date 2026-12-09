namespace DbdPatchRecap.Ingestion.Model;

/// <summary>Texte complet d'un élément porté par un bloc de la note (ADR 0006).</summary>
public sealed record ElementStateSnapshot(string ElementKey, int BlockOrdinal, IReadOnlyList<string> Lines);
