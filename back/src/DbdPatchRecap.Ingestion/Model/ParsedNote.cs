namespace DbdPatchRecap.Ingestion.Model;

/// <summary>
/// Résultat de l'analyse d'une révision archivée : tout ce qui en dérive, remplacé en bloc par
/// <see cref="Abstractions.IIngestionStore.ReplaceDerivedAsync"/>. Les éléments sont désignés par leur clé
/// (<c>{kind}:{slug}</c>) : l'ingestion n'a pas accès à la base.
/// </summary>
/// <param name="SourceNoteId">Révision analysée (<see cref="ArchivedNote.Id"/>).</param>
/// <param name="ParserVersion">Version des règles d'analyse, stockée sur le patch.</param>
/// <param name="Patches">
/// Patchs que la note documente. Vide pour une annonce sans patch (annonce générale, PTB-to-Live
/// sans patch live publié). Plusieurs pour un titre multiversion dont chaque version a sa propre note
/// (<c>Updates 1.2.0 &amp; 1.2.1</c>) : sections, blocs et états se rattachent alors au patch
/// <see cref="ParsedPatch.Primary"/>. Une version citée seulement en second (6.1.2 dans <c>6.1.2/6.1.3</c>) n'a pas de patch.
/// </param>
/// <param name="Sections">Titres, dans l'ordre de la note.</param>
/// <param name="Blocks">Blocs, dans l'ordre de la note ; chaque ligne feuille y figure exactement une fois.</param>
/// <param name="ElementStates">Textes complets d'éléments portés par des blocs de cette note.</param>
/// <param name="DiscoveredElements">Éléments absents du référentiel, créés s'ils n'existent pas encore.</param>
public sealed record ParsedNote(
    long SourceNoteId,
    int ParserVersion,
    IReadOnlyList<ParsedPatch> Patches,
    IReadOnlyList<ParsedSection> Sections,
    IReadOnlyList<ParsedBlock> Blocks,
    IReadOnlyList<ElementStateSnapshot> ElementStates,
    IReadOnlyList<DiscoveredElement> DiscoveredElements)
{
    /// <summary>Note archivée sans rattachement : ses anciennes données dérivées sont retirées.</summary>
    public static ParsedNote Unattached(long sourceNoteId, int parserVersion) =>
        new(sourceNoteId, parserVersion, [], [], [], [], []);

    /// <summary>
    /// Anciens noms relevés par un signal de renommage (« Second Wind - Steve Harrington Perk (was Renewal) ») :
    /// alias datés du dernier patch live où l'ancien nom avait cours. Une note seule ne fait qu'en ajouter ; ils sont
    /// recalculés à chaque rejeu complet (les alias <c>discovered</c> sont effacés puis redonnés par les notes).
    /// </summary>
    public IReadOnlyList<ElementAliasSignal> Aliases { get; init; } = [];
}
