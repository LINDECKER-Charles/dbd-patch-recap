using System.Runtime.CompilerServices;
using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Infrastructure.Persistence;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DbdPatchRecap.Infrastructure.Ingestion;

internal sealed class EfIngestionStore(RecapDbContext database, TimeProvider timeProvider) : IIngestionStore
{
    /// <summary>Verrou consultatif PostgreSQL qui sérialise les exécutions : deux rejeux concurrents dupliqueraient des blocs.</summary>
    private const long IngestionLockKey = 0x44_42_44_52_65_63_61_70; // « DBDRecap »

    /// <summary>Attente maximale du verrou : un rejeu complet dure moins d'une minute.</summary>
    private static readonly TimeSpan LockTimeout = TimeSpan.FromMinutes(10);

    private const string InterruptedRunError = "Exécution interrompue avant sa clôture (arrêt du processus).";

    private long? _runId;

    // Écriture faite dans la transaction en cours, pas encore validée : la validation marque l'exécution changed_data.
    private bool _pendingChange;

    public async Task<T> ExecuteAtomicallyAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (database.Database.CurrentTransaction is not null)
        {
            throw new InvalidOperationException("Une unité atomique est déjà ouverte sur ce magasin.");
        }

        try
        {
            await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await AcquireIngestionLockAsync(cancellationToken).ConfigureAwait(false);
            var result = await work(cancellationToken).ConfigureAwait(false);
            await CommitAsync(transaction, cancellationToken).ConfigureAwait(false);
            return result;
        }
        finally
        {
            _pendingChange = false;
            database.ChangeTracker.Clear();
        }
    }

    private async Task AcquireIngestionLockAsync(CancellationToken cancellationToken)
    {
        var timeout = database.Database.GetCommandTimeout();
        database.Database.SetCommandTimeout(LockTimeout);
        try
        {
            // Verrou de transaction : relâché à la validation, à l'annulation ou à la perte de la connexion.
            await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({IngestionLockKey})", cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            database.Database.SetCommandTimeout(timeout);
        }
    }

    /// <summary>Exécute une écriture dans l'unité atomique ouverte, sinon dans sa propre transaction.</summary>
    private async Task<T> WriteAsync<T>(Func<Task<T>> write, CancellationToken cancellationToken)
    {
        try
        {
            if (database.Database.CurrentTransaction is not null)
            {
                return await write().ConfigureAwait(false);
            }

            try
            {
                await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
                var result = await write().ConfigureAwait(false);
                await CommitAsync(transaction, cancellationToken).ConfigureAwait(false);
                return result;
            }
            finally
            {
                _pendingChange = false;
            }
        }
        finally
        {
            // Une portée sert plusieurs notes : rien d'une écriture, réussie ou annulée, ne doit rester suivi.
            database.ChangeTracker.Clear();
        }
    }

    private async Task WriteAsync(Func<Task> write, CancellationToken cancellationToken) =>
        await WriteAsync(
                async () =>
                {
                    await write().ConfigureAwait(false);
                    return true;
                },
                cancellationToken)
            .ConfigureAwait(false);

    private async Task CommitAsync(IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        if (_pendingChange && _runId is { } runId)
        {
            await database.IngestionRuns
                .Where(run => run.Id == runId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(run => run.ChangedData, true), cancellationToken)
                .ConfigureAwait(false);
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<ArchiveOutcome> ArchiveAsync(RawNote note, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(note);
        return WriteAsync(() => ArchiveCoreAsync(note, cancellationToken), cancellationToken);
    }

    /// <summary>Empreinte d'une révision ; la migration <c>RevisionFingerprint</c> la recalcule en SQL à l'identique.</summary>
    internal static string RevisionHash(string title, string content) => ContentHash.Sha256Hex(title + "\n" + content);

    private async Task<ArchiveOutcome> ArchiveCoreAsync(RawNote note, CancellationToken cancellationToken)
    {
        var revision = RevisionHash(note.Title, note.Content);
        var revisions = await database.SourceNotes
            .Where(stored => stored.Source == note.Source && stored.ExternalId == note.ExternalId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var current = revisions.SingleOrDefault(stored => stored.SupersededById is null);
        var identical = revisions.SingleOrDefault(stored => stored.RevisionSha256 == revision);

        if (identical is not null && identical == current)
        {
            return new ArchiveOutcome(identical.Id, ArchiveStatus.Unchanged);
        }

        ArchiveOutcome outcome;
        if (identical is not null)
        {
            // Retour à une révision déjà archivée : elle redevient courante, sans doublon.
            identical.SupersededById = null;
            current!.SupersededById = identical.Id;
            outcome = new ArchiveOutcome(identical.Id, ArchiveStatus.Revised);
        }
        else
        {
            var created = new SourceNote
            {
                Source = note.Source,
                ExternalId = note.ExternalId,
                Title = note.Title,
                Url = note.Url,
                PublishedAt = note.PublishedAt.ToUniversalTime(),
                FetchedAt = timeProvider.GetUtcNow(),
                Content = note.Content,
                ContentSha256 = ContentHash.Sha256Hex(note.Content),
                RevisionSha256 = revision,
                Tags = [.. note.Tags],
            };
            database.SourceNotes.Add(created);
            await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            current?.SupersededById = created.Id;
            outcome = new ArchiveOutcome(created.Id, current is null ? ArchiveStatus.Created : ArchiveStatus.Revised);
        }

        await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _pendingChange = true;
        return outcome;
    }

    public Task RecordAliasAsync(long sourceNoteId, string externalId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalId);
        return WriteAsync(
            async () =>
            {
                if (await database.SourceNoteAliases.AnyAsync(alias => alias.ExternalId == externalId, cancellationToken).ConfigureAwait(false))
                {
                    return;
                }

                database.SourceNoteAliases.Add(new SourceNoteAlias { SourceNoteId = sourceNoteId, ExternalId = externalId });
                await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                _pendingChange = true;
            },
            cancellationToken);
    }

    public async IAsyncEnumerable<ArchivedNote> StreamCurrentNotesAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var notes = database.SourceNotes
            .AsNoTracking()
            .Where(note => note.SupersededById == null)
            .OrderBy(note => note.PublishedAt)
            .ThenBy(note => note.Id)
            .Select(note => new ArchivedNote(
                note.Id, note.Source, note.ExternalId, note.Title, note.Url, note.PublishedAt, note.FetchedAt, note.Content, note.ContentSha256, note.Tags))
            .AsAsyncEnumerable()
            .WithCancellation(cancellationToken)
            .ConfigureAwait(false);

        await foreach (var note in notes)
        {
            yield return note;
        }
    }

    public async Task<DateTimeOffset?> GetOldestPublicationAsync(CancellationToken cancellationToken) =>
        await database.SourceNotes.MinAsync(note => (DateTimeOffset?)note.PublishedAt, cancellationToken).ConfigureAwait(false);

    public async Task<CatalogSnapshot> LoadCatalogAsync(CancellationToken cancellationToken)
    {
        var entries = await database.Elements
            .AsNoTracking()
            .Where(element => element.Origin == ElementOrigin.Catalog)
            .OrderBy(element => element.Key)
            .Select(element => new CatalogEntry(
                element.Key,
                element.Kind,
                element.Name,
                element.Role,
                element.Owner == null ? null : element.Owner.Key,
                element.Origin,
                element.Aliases.Where(alias => alias.Source == AliasSource.Catalog).OrderBy(alias => alias.Id).Select(alias => alias.Alias).ToList(),
                element.ChapterNumber,
                element.ReleaseDate))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new CatalogSnapshot(entries);
    }

    public async Task<IReadOnlyList<KnownPatch>> LoadPatchesAsync(CancellationToken cancellationToken)
    {
        var rows = await database.Patches
            .AsNoTracking()
            .OrderBy(patch => patch.VersionSort)
            .ThenBy(patch => patch.Channel)
            .Select(patch => new { patch.Version, patch.Channel, patch.Type, patch.ReleasedOn })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return [.. rows.Select(row => new KnownPatch(GameVersion.Parse(row.Version), row.Channel, row.Type, row.ReleasedOn))];
    }

    public Task ReplaceDerivedAsync(ParsedNote note, CancellationToken cancellationToken)
    {
        ParsedNoteValidator.Validate(note);
        return WriteAsync(
            async () =>
            {
                await ReplaceNoteAsync(note, cancellationToken).ConfigureAwait(false);
                await RemoveEmptyPatchesAsync(cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    public Task ReplaceArchiveDerivedAsync(int parserVersion, IReadOnlyList<ParsedNote> notes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notes);
        foreach (var note in notes)
        {
            ParsedNoteValidator.Validate(note);
        }

        return WriteAsync(
            async () =>
            {
                // Anciens noms relevés par l'analyse : chaque note les redonne, datés à nouveau.
                await database.ElementAliases.Where(alias => alias.Source == AliasSource.Discovered).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                foreach (var note in notes)
                {
                    await ReplaceNoteAsync(note, cancellationToken).ConfigureAwait(false);
                    database.ChangeTracker.Clear();
                }

                await RemoveSupersededDerivedAsync(cancellationToken).ConfigureAwait(false);
                await RemoveEmptyPatchesAsync(cancellationToken).ConfigureAwait(false);
                await RemoveOrphanDiscoveriesAsync(cancellationToken).ConfigureAwait(false);

                // Un patch dont toutes les notes ont échoué garde ses données, mais l'archive a bien été rejouée à cette version.
                await database.Patches
                    .Where(patch => patch.ParserVersion != parserVersion)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(patch => patch.ParserVersion, parserVersion), cancellationToken)
                    .ConfigureAwait(false);
            },
            cancellationToken);
    }

    private async Task ReplaceNoteAsync(ParsedNote note, CancellationToken cancellationToken)
    {
        if (!await database.SourceNotes.AnyAsync(stored => stored.Id == note.SourceNoteId, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException($"Note {note.SourceNoteId} absente de l'archive.");
        }

        await new DerivedDataWriter(database, timeProvider.GetUtcNow()).ReplaceAsync(note, cancellationToken).ConfigureAwait(false);
        _pendingChange = true;
    }

    /// <summary>Une annonce révisée n'est servie que par sa révision courante : les données des précédentes partent.</summary>
    private async Task RemoveSupersededDerivedAsync(CancellationToken cancellationToken)
    {
        var superseded = database.SourceNotes.Where(note => note.SupersededById != null).Select(note => note.Id);
        await database.ChangeBlocks.Where(block => superseded.Contains(block.SourceNoteId)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await database.Sections.Where(section => superseded.Contains(section.SourceNoteId)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await database.PatchNotes.Where(link => superseded.Contains(link.SourceNoteId)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task RemoveEmptyPatchesAsync(CancellationToken cancellationToken) =>
        await database.Patches.Where(patch => !patch.Notes.Any()).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Supprime les éléments découverts que plus aucun bloc, état ni élément ne rattache. Par passes : un propriétaire
    /// découvert (killer sous licence) ne part qu'après ses add-ons orphelins.
    /// </summary>
    private async Task RemoveOrphanDiscoveriesAsync(CancellationToken cancellationToken)
    {
        int removed;
        do
        {
            removed = await database.Elements
                .Where(element => element.Origin == ElementOrigin.Discovered
                    && !database.BlockElements.Any(link => link.ElementId == element.Id)
                    && !database.ElementStates.Any(state => state.ElementId == element.Id)
                    && !database.Elements.Any(child => child.OwnerId == element.Id))
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        while (removed > 0);
    }

    public async Task<bool> NeedsReparseAsync(int parserVersion, CancellationToken cancellationToken)
    {
        if (await database.Patches.AnyAsync(patch => patch.ParserVersion != parserVersion, cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        if (!await database.Patches.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return await database.SourceNotes.AnyAsync(cancellationToken).ConfigureAwait(false);
        }

        // Statut indifférent : un seed-catalog clos d'office après un arrêt brutal a pu valider ses changements, et un
        // rejeu validé dont une note a échoué reste la dernière analyse (le rejouer ne la corrigerait pas).
        var finished = database.IngestionRuns.AsNoTracking().Where(run => run.FinishedAt != null);
        var lastSeedChange = await finished
            .Where(run => run.Kind == IngestionRunKind.SeedCatalog && run.ChangedData)
            .MaxAsync(run => run.FinishedAt, cancellationToken)
            .ConfigureAwait(false);
        var lastAnalysis = await finished
            .Where(run => run.Kind != IngestionRunKind.SeedCatalog && run.ParsedNotes > 0)
            .MaxAsync(run => run.FinishedAt, cancellationToken)
            .ConfigureAwait(false);
        return lastSeedChange is not null && (lastAnalysis is null || lastSeedChange > lastAnalysis);
    }

    public async Task<long> StartRunAsync(IngestionRunKind kind, CancellationToken cancellationToken)
    {
        var run = new IngestionRun { Kind = kind, StartedAt = timeProvider.GetUtcNow(), Status = IngestionRunStatus.Running };
        database.IngestionRuns.Add(run);
        try
        {
            await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            database.ChangeTracker.Clear();
        }

        _runId = run.Id;
        return run.Id;
    }

    public async Task CompleteRunAsync(long runId, RunTally tally, string? failure, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tally);
        var finishedAt = timeProvider.GetUtcNow();
        var status = failure is null ? IngestionRunStatus.Ok : IngestionRunStatus.Failed;
        var changed = tally.ChangedData;
        var updated = await database.IngestionRuns
            .Where(run => run.Id == runId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(run => run.FinishedAt, finishedAt)
                    .SetProperty(run => run.Status, status)
                    .SetProperty(run => run.Fetched, tally.Fetched)
                    .SetProperty(run => run.NewNotes, tally.NewNotes)
                    .SetProperty(run => run.ParsedNotes, tally.ParsedNotes)
                    .SetProperty(run => run.ChangedData, run => run.ChangedData || changed)
                    .SetProperty(run => run.Error, failure),
                cancellationToken)
            .ConfigureAwait(false);
        if (updated != 1)
        {
            throw new InvalidOperationException($"Exécution {runId} introuvable.");
        }

        _runId = _runId == runId ? null : _runId;
    }

    public Task<int> CloseInterruptedRunsAsync(CancellationToken cancellationToken)
    {
        var finishedAt = timeProvider.GetUtcNow();

        // Collecte, import et rejeu n'écrivent que dans une transaction qui marque leur exécution : leur changed_data est
        // exact. Seul le seed-catalog valide avant sa clôture : il a pu changer le référentiel.
        return database.IngestionRuns
            .Where(run => run.FinishedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(run => run.FinishedAt, finishedAt)
                    .SetProperty(run => run.Status, IngestionRunStatus.Failed)
                    .SetProperty(run => run.ChangedData, run => run.ChangedData || run.Kind == IngestionRunKind.SeedCatalog)
                    .SetProperty(run => run.Error, run => run.Error ?? InterruptedRunError),
                cancellationToken);
    }
}
