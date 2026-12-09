using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Domain.Entities;

/// <summary>Une version publiée sur un canal ; unique par (<see cref="Version"/>, <see cref="Channel"/>).</summary>
public class Patch
{
    public long Id { get; set; }

    /// <summary>Identifiant public : <c>10.3.0</c> en live, <c>10.3.0-ptb</c> en PTB.</summary>
    public required string Slug { get; set; }

    /// <summary>Version normalisée (<c>10.2.2b</c>).</summary>
    public required string Version { get; set; }

    /// <summary>Clé de tri de la version (<see cref="Versions.GameVersion.SortKey"/>).</summary>
    public long VersionSort { get; set; }

    public Channel Channel { get; set; }

    public PatchType Type { get; set; }

    public string? Name { get; set; }

    /// <summary>Numéro de chapitre, en texte (<c>28.5</c> existe).</summary>
    public string? ChapterNumber { get; set; }

    /// <summary>Date UTC de publication de la note principale.</summary>
    public DateOnly ReleasedOn { get; set; }

    /// <summary>La note décrit le patch en entier (faux pour un résumé d'avant le plancher).</summary>
    public bool Complete { get; set; }

    /// <summary>
    /// Version des règles du dernier rejeu qui a couvert ce patch. Ses données en sont issues, sauf si toutes ses notes
    /// ont échoué à ce rejeu : l'exécution, en échec, les nomme, et les données précédentes restent servies.
    /// </summary>
    public int ParserVersion { get; set; }

    public DateTimeOffset ParsedAt { get; set; }

    public List<PatchNote> Notes { get; set; } = [];

    public List<Section> Sections { get; set; } = [];

    public List<ChangeBlock> Blocks { get; set; } = [];
}
