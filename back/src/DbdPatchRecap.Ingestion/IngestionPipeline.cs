using System.Diagnostics;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Steam;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DbdPatchRecap.Ingestion;

/// <summary>
/// Collecte → archive immuable → analyse de toute l'archive → persistance. L'analyse est toujours rejouée en entier :
/// rattachements, découvertes et « ajout au premier patch live » dépendent des autres notes, et le résultat ne doit
/// pas dépendre de l'ordre d'arrivée. Archive et rejeu d'une exécution forment une seule transaction : une annonce n'est
/// jamais archivée sans que son analyse soit validée avec elle.
/// </summary>
public sealed partial class IngestionPipeline(
    ISteamNewsClient steam,
    IIngestionStore store,
    INoteParser parser,
    IOptions<IngestionOptions> options,
    ILogger<IngestionPipeline> logger) : IIngestionPipeline
{
    public async Task CollectAsync(RunTally tally, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tally);
        var settings = options.Value;
        var oldest = await store.GetOldestPublicationAsync(cancellationToken).ConfigureAwait(false);
        var notes = SteamHistory.Reaches(oldest, settings.HistoryFloor)
            ? await steam.GetAnnouncementsAsync(null, settings.RecentCount, cancellationToken).ConfigureAwait(false)
            : await SteamHistory.FetchAllAsync(steam, settings.HistoryPageSize, settings.MaxHistoryPages, settings.HistoryFloor, cancellationToken).ConfigureAwait(false);
        await IngestAsync(notes, tally, cancellationToken).ConfigureAwait(false);
    }

    public async Task ImportFileAsync(string path, RunTally tally, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(tally);
        var file = File.OpenRead(path);
        IReadOnlyList<RawNote> notes;
        await using (file.ConfigureAwait(false))
        {
            notes = await SteamNewsDocument.ReadAsync(file, cancellationToken).ConfigureAwait(false);
        }

        await IngestAsync(notes, tally, cancellationToken).ConfigureAwait(false);
    }

    public async Task ReparseAsync(RunTally tally, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tally);
        var replay = await store.ExecuteAtomicallyAsync(ReplayAsync, cancellationToken).ConfigureAwait(false);
        Record(tally, 0, replay);
    }

    private async Task IngestAsync(IReadOnlyList<RawNote> notes, RunTally tally, CancellationToken cancellationToken)
    {
        tally.AddFetched(notes.Count);
        var (archived, replay) = await store.ExecuteAtomicallyAsync(
                async token =>
                {
                    var count = await ArchiveAsync(notes, token).ConfigureAwait(false);
                    var outcome = count > 0 || await store.NeedsReparseAsync(parser.Version, token).ConfigureAwait(false)
                        ? await ReplayAsync(token).ConfigureAwait(false)
                        : null;
                    return (count, outcome);
                },
                cancellationToken)
            .ConfigureAwait(false);

        if (replay is null)
        {
            Log.UpToDate(logger, notes.Count);
        }

        Record(tally, archived, replay);
    }

    private async Task<int> ArchiveAsync(IReadOnlyList<RawNote> notes, CancellationToken cancellationToken)
    {
        var archived = 0;
        foreach (var group in SteamDuplicates.Group(notes))
        {
            var outcome = await store.ArchiveAsync(group.Kept, cancellationToken).ConfigureAwait(false);
            archived += outcome.IsNew ? 1 : 0;
            foreach (var duplicate in group.Discarded)
            {
                await store.RecordAliasAsync(outcome.SourceNoteId, duplicate, cancellationToken).ConfigureAwait(false);
            }
        }

        return archived;
    }

    private async Task<ReplayOutcome> ReplayAsync(CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        var archive = new List<ArchivedNote>();
        await foreach (var note in store.StreamCurrentNotesAsync(cancellationToken).ConfigureAwait(false))
        {
            archive.Add(note);
        }

        // Copies archivées dans des collectes distinctes (l'original puis sa copie auto_migrated) : une seule est analysée.
        var groups = SteamDuplicates.Group(archive.Select(ToRaw));
        var byExternalId = archive.ToDictionary(note => note.ExternalId, StringComparer.Ordinal);
        var kept = groups.Select(group => byExternalId[group.Kept.ExternalId]).ToList();
        var catalog = await store.LoadCatalogAsync(cancellationToken).ConfigureAwait(false);
        var outcomes = new ArchiveAnalyzer(parser).Analyze(kept, catalog);

        var failures = new List<string>();
        var parsed = new List<ParsedNote>(outcomes.Count);
        foreach (var outcome in outcomes)
        {
            if (outcome.Parsed is null)
            {
                Log.NoteFailed(logger, outcome.Error, outcome.Note.Id, outcome.Note.Title);
                failures.Add($"{outcome.Note.Id} « {outcome.Note.Title} »");
            }
            else
            {
                parsed.Add(outcome.Parsed);
            }
        }

        var copies = groups
            .SelectMany(group => group.Discarded.Select(duplicate => (Keeper: byExternalId[group.Kept.ExternalId], Copy: byExternalId[duplicate])))
            .ToList();
        await store.ReplaceArchiveDerivedAsync(
                parser.Version,
                [.. parsed, .. copies.Select(pair => ParsedNote.Unattached(pair.Copy.Id, parser.Version))],
                cancellationToken)
            .ConfigureAwait(false);
        foreach (var (keeper, copy) in copies)
        {
            await store.RecordAliasAsync(keeper.Id, copy.ExternalId, cancellationToken).ConfigureAwait(false);
        }

        var attached = parsed.Count(note => note.Patches.Count > 0);
        Log.Replayed(logger, archive.Count, attached, failures.Count, watch.ElapsedMilliseconds);
        return new ReplayOutcome(parsed.Count, failures);
    }

    /// <summary>Reporte au journal ce que la transaction a validé, puis signale les notes dont l'analyse a échoué.</summary>
    private static void Record(RunTally tally, int archived, ReplayOutcome? replay)
    {
        for (var index = 0; index < archived; index++)
        {
            tally.NoteArchived();
        }

        if (replay is null)
        {
            return;
        }

        // Un rejeu réécrit toujours les données dérivées, même quand aucune note n'a pu être analysée.
        tally.MarkDataChanged();
        for (var index = 0; index < replay.Parsed; index++)
        {
            tally.NoteParsed();
        }

        if (replay.Failures.Count > 0)
        {
            throw new InvalidOperationException($"Analyse impossible pour {replay.Failures.Count} note(s) : {string.Join(", ", replay.Failures)}.");
        }
    }

    private static RawNote ToRaw(ArchivedNote note) =>
        new(note.Source, note.ExternalId, note.Title, note.Url, note.PublishedAt, note.Content, note.Tags);

    private sealed record ReplayOutcome(int Parsed, IReadOnlyList<string> Failures);

    private static partial class Log
    {
        [LoggerMessage(EventId = 4000, Level = LogLevel.Information, Message = "Archive à jour : {Received} annonces reçues, aucune analyse à rejouer.")]
        public static partial void UpToDate(ILogger logger, int received);

        [LoggerMessage(EventId = 4001, Level = LogLevel.Information, Message = "Archive rejouée : {Notes} notes, {Attached} rattachées à un patch, {Failures} en échec, {ElapsedMs} ms.")]
        public static partial void Replayed(ILogger logger, int notes, int attached, int failures, long elapsedMs);

        [LoggerMessage(EventId = 4002, Level = LogLevel.Error, Message = "Analyse impossible de la note {NoteId} « {Title} ».")]
        public static partial void NoteFailed(ILogger logger, Exception? exception, long noteId, string title);
    }
}
