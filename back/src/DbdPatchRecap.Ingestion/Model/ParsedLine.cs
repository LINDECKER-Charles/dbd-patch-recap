using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Ingestion.Model;

/// <param name="Ordinal">Rang de la ligne dans le bloc.</param>
/// <param name="Depth">0 pour la ligne de tête du bloc.</param>
/// <param name="Text">Texte d'origine, espaces normalisés, jamais réécrit.</param>
/// <param name="PreviousValue">Contenu de « (was …) » : annotation seulement.</param>
/// <param name="DevNote">Note de développeur rattachée au bloc.</param>
/// <param name="Heading">Ligne-titre d'un groupe (nom d'élément en tête de bloc).</param>
public sealed record ParsedLine(
    int Ordinal,
    int Depth,
    string Text,
    LineStatus Status,
    string? PreviousValue,
    bool DevNote,
    bool Heading);
