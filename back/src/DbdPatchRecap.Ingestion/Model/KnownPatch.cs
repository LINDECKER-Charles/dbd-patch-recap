using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;

namespace DbdPatchRecap.Ingestion.Model;

/// <summary>Patch déjà en base : sert au rattachement des PTB-to-Live et à la règle « ajout au premier patch ».</summary>
public sealed record KnownPatch(GameVersion Version, Channel Channel, PatchType Type, DateOnly ReleasedOn);
