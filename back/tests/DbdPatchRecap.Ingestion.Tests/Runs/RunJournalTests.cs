using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Runs;

namespace DbdPatchRecap.Ingestion.Tests.Runs;

public sealed class RunJournalTests
{
    [Fact]
    public async Task A_successful_run_is_closed_without_error()
    {
        var store = new RecordingStore();

        var tally = await new RunJournal(store).ExecuteAsync(
            IngestionRunKind.Collect,
            (runTally, _) =>
            {
                runTally.AddFetched(3);
                runTally.NoteArchived();
                return Task.CompletedTask;
            },
            CancellationToken.None);

        Assert.Equal(IngestionRunKind.Collect, store.StartedKind);
        Assert.Null(store.Failure);
        Assert.Same(tally, store.Tally);
        Assert.Equal(3, tally.Fetched);
        Assert.False(tally.ChangedData);
    }

    [Fact]
    public async Task A_failed_run_keeps_what_was_committed_and_rethrows()
    {
        var store = new RecordingStore();

        await Assert.ThrowsAsync<InvalidOperationException>(() => new RunJournal(store).ExecuteAsync(
            IngestionRunKind.Reparse,
            (runTally, _) =>
            {
                runTally.NoteParsed();
                throw new InvalidOperationException("analyse impossible");
            },
            CancellationToken.None));

        Assert.Equal("InvalidOperationException: analyse impossible", store.Failure);
        Assert.True(store.Tally!.ChangedData);
        Assert.Equal(1, store.Tally.ParsedNotes);
    }

    private sealed class RecordingStore : IIngestionStore
    {
        public IngestionRunKind? StartedKind { get; private set; }

        public RunTally? Tally { get; private set; }

        public string? Failure { get; private set; }

        public Task<long> StartRunAsync(IngestionRunKind kind, CancellationToken cancellationToken)
        {
            StartedKind = kind;
            return Task.FromResult(7L);
        }

        public Task CompleteRunAsync(long runId, RunTally tally, string? failure, CancellationToken cancellationToken)
        {
            Assert.Equal(7L, runId);
            Tally = tally;
            Failure = failure;
            return Task.CompletedTask;
        }

        public Task<T> ExecuteAtomicallyAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ArchiveOutcome> ArchiveAsync(RawNote note, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task RecordAliasAsync(long sourceNoteId, string externalId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public IAsyncEnumerable<ArchivedNote> StreamCurrentNotesAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<DateTimeOffset?> GetOldestPublicationAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<CatalogSnapshot> LoadCatalogAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<KnownPatch>> LoadPatchesAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task ReplaceDerivedAsync(ParsedNote note, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task ReplaceArchiveDerivedAsync(int parserVersion, IReadOnlyList<ParsedNote> notes, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> NeedsReparseAsync(int parserVersion, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<int> CloseInterruptedRunsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
