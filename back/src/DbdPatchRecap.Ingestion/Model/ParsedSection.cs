using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Ingestion.Model;

/// <param name="Ordinal">Rang du titre dans la note, unique dans la note.</param>
/// <param name="ParentOrdinal">Rang du titre englobant, <c>null</c> à la racine.</param>
/// <param name="Path">Libellés d'origine des titres englobants puis de celui-ci.</param>
/// <param name="Topic">Thème d'une section de correctifs (Bug Fixes &gt; Perks → <see cref="Category.Perks"/>).</param>
public sealed record ParsedSection(
    int Ordinal,
    int? ParentOrdinal,
    string Label,
    IReadOnlyList<string> Path,
    BlockRole Role,
    Category Category,
    Category? Topic);
