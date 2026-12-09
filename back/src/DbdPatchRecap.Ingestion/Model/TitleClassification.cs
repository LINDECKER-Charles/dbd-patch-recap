using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;

namespace DbdPatchRecap.Ingestion.Model;

/// <param name="Versions">Versions citées par le titre, la principale (la plus haute) en premier.</param>
/// <param name="Type">Type de patch, <c>null</c> hors <see cref="NoteClass.Live"/> et <see cref="NoteClass.Ptb"/>.</param>
/// <param name="Name">Nom de chapitre extrait d'un titre à barre verticale, sinon <c>null</c>.</param>
public sealed record TitleClassification(NoteClass Class, IReadOnlyList<GameVersion> Versions, PatchType? Type, string? Name);
