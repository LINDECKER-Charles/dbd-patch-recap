using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Abstractions;

/// <summary>
/// Persistance de l'ingestion : archive brute, données dérivées, journal des exécutions. Une instance sert une seule
/// commande : l'exécution ouverte par <see cref="StartRunAsync"/> est marquée <c>changed_data</c> dans la transaction
/// même de sa première écriture, pour que la version des données ne puisse jamais retarder sur la base.
/// </summary>
public interface IIngestionStore
{
    /// <summary>
    /// Exécute <paramref name="work"/> dans une seule transaction, réservée à une exécution à la fois : archive et
    /// données dérivées deviennent visibles ensemble, avec la version des données ; une erreur ou un arrêt brutal n'en
    /// laisse rien. Les écritures appelées pendant <paramref name="work"/> s'y joignent.
    /// </summary>
    Task<T> ExecuteAtomicallyAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken);

    /// <summary>
    /// Archive une annonce. Une révision est identifiée par (source, identifiant externe, SHA-256 du titre et du
    /// contenu) : un titre ou un contenu modifié crée une révision et la précédente pointe vers elle ; le retour à une
    /// révision connue la rend de nouveau courante. Rien n'est jamais supprimé.
    /// </summary>
    Task<ArchiveOutcome> ArchiveAsync(RawNote note, CancellationToken cancellationToken);

    /// <summary>Rattache un doublon écarté chez la source (copie <c>auto_migrated</c>) à la note gardée. Idempotent.</summary>
    Task RecordAliasAsync(long sourceNoteId, string externalId, CancellationToken cancellationToken);

    /// <summary>Révisions courantes de toutes les annonces, de la plus ancienne à la plus récente publication.</summary>
    IAsyncEnumerable<ArchivedNote> StreamCurrentNotesAsync(CancellationToken cancellationToken);

    /// <summary>Publication la plus ancienne de l'archive, <c>null</c> si elle est vide.</summary>
    Task<DateTimeOffset?> GetOldestPublicationAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Référentiel du seed seulement (éléments <c>catalog</c> et leurs alias <c>catalog</c>) : éléments découverts et
    /// anciens noms relevés dans les notes sont des résultats d'analyse, recalculés à chaque rejeu.
    /// </summary>
    Task<CatalogSnapshot> LoadCatalogAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<KnownPatch>> LoadPatchesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Remplace toutes les données dérivées d'une note : liens aux patchs, sections, blocs, lignes, rattachements et
    /// états. Crée ou met à jour les patchs cités et les éléments découverts, retire les patchs qui n'ont plus aucune note.
    /// </summary>
    Task ReplaceDerivedAsync(ParsedNote note, CancellationToken cancellationToken);

    /// <summary>
    /// Rejeu complet : remplace les données dérivées de chaque note analysée (<see cref="ReplaceDerivedAsync"/>), retire
    /// celles des révisions remplacées et les patchs sans note, puis repart du référentiel du seed : les anciens noms
    /// relevés sont recalculés, les éléments découverts que plus rien ne rattache sont supprimés. Les données d'une note
    /// absente de <paramref name="notes"/> (analyse en échec) sont laissées telles quelles ; tous les patchs prennent
    /// <paramref name="parserVersion"/>, pour qu'une note qui échoue à cette version ne relance pas un rejeu à chaque collecte.
    /// </summary>
    Task ReplaceArchiveDerivedAsync(int parserVersion, IReadOnlyList<ParsedNote> notes, CancellationToken cancellationToken);

    /// <summary>
    /// Vrai quand les données dérivées ne reflètent plus l'archive : analyse d'une autre version des règles, référentiel
    /// rechargé avec changements depuis la dernière analyse, ou archive jamais analysée.
    /// </summary>
    Task<bool> NeedsReparseAsync(int parserVersion, CancellationToken cancellationToken);

    Task<long> StartRunAsync(IngestionRunKind kind, CancellationToken cancellationToken);

    /// <summary>
    /// Clôt une exécution : <c>ok</c> sans erreur, <c>failed</c> sinon, avec les compteurs atteints. <c>changed_data</c>,
    /// posé par une écriture validée, n'est jamais remis à faux.
    /// </summary>
    Task CompleteRunAsync(long runId, RunTally tally, string? failure, CancellationToken cancellationToken);

    /// <summary>
    /// Clôt en <c>failed</c> les exécutions restées ouvertes par un arrêt brutal du processus. Réservé au démarrage du
    /// service : une commande ponctuelle peut tourner en même temps. Renvoie le nombre d'exécutions closes.
    /// </summary>
    Task<int> CloseInterruptedRunsAsync(CancellationToken cancellationToken);
}
