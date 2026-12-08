using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;

namespace DbdPatchRecap.Ingestion.Model;

/// <summary>
/// Patch documenté par une note, et rôle de la note pour ce patch. Les métadonnées (type, nom,
/// date, complétude) font foi quand <see cref="NoteKind"/> vaut <see cref="NoteKind.Main"/> ; une
/// note secondaire ne les fixe que si le patch n'existe pas encore.
/// </summary>
/// <param name="ReleasedOn">Date UTC de publication de la note principale (ADR 0002).</param>
/// <param name="ChapterNumber">Numéro de chapitre en texte (<c>28.5</c>), <c>null</c> hors chapitre.</param>
/// <param name="Primary">Patch qui reçoit sections, blocs et états de la note ; exactement un par note.</param>
public sealed record ParsedPatch(
    GameVersion Version,
    Channel Channel,
    PatchType Type,
    string? Name,
    string? ChapterNumber,
    DateOnly ReleasedOn,
    bool Complete,
    NoteKind NoteKind,
    bool Primary);
