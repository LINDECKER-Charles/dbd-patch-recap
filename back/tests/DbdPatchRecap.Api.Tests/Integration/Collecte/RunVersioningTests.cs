using DbdPatchRecap.Api.Tests.Fixtures;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Ingestion;
using DbdPatchRecap.Infrastructure.Persistence;
using DbdPatchRecap.Ingestion.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace DbdPatchRecap.Api.Tests.Integration.Collecte;

/// <summary>La version des données avance avec la transaction qui change la base, même si le processus meurt ensuite.</summary>
public sealed class RunVersioningTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTimeOffset PublishedAt = new(2026, 12, 1, 18, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));

    private async Task<long> CurrentVersionAsync()
    {
        await using var database = CreateDbContext();
        return await new DataVersionReader(database).GetCurrentAsync(CancellationToken.None);
    }

    [Fact]
    public async Task A_run_killed_after_its_commit_has_already_moved_the_data_version()
    {
        long runId;
        await using (var database = CreateDbContext())
        {
            var store = new EfIngestionStore(database, _time);
            runId = await store.StartRunAsync(IngestionRunKind.Collect, CancellationToken.None);
            await store.ExecuteAtomicallyAsync(token => store.ArchiveAsync(CollecteNotes.Bugfix("301", "10.3.1", PublishedAt), token), CancellationToken.None);

            // Arrêt brutal : CompleteRunAsync n'est jamais appelé.
        }

        Assert.Equal(runId, await CurrentVersionAsync());
    }

    [Fact]
    public async Task A_run_that_writes_nothing_leaves_the_version_alone_and_closing_keeps_the_flag()
    {
        await using var database = CreateDbContext();
        var store = new EfIngestionStore(database, _time);
        var changed = await store.StartRunAsync(IngestionRunKind.Collect, CancellationToken.None);
        await store.ExecuteAtomicallyAsync(token => store.ArchiveAsync(CollecteNotes.Bugfix("311", "10.3.1", PublishedAt), token), CancellationToken.None);
        await store.CompleteRunAsync(changed, new RunTally(), null, CancellationToken.None);

        var idle = await store.StartRunAsync(IngestionRunKind.Collect, CancellationToken.None);
        await store.ExecuteAtomicallyAsync(token => store.ArchiveAsync(CollecteNotes.Bugfix("311", "10.3.1", PublishedAt), token), CancellationToken.None);
        await store.CompleteRunAsync(idle, new RunTally(), null, CancellationToken.None);

        Assert.Equal(changed, await CurrentVersionAsync());
        Assert.True((await database.IngestionRuns.AsNoTracking().SingleAsync(run => run.Id == changed)).ChangedData);
    }

    [Fact]
    public async Task Interrupted_runs_are_closed_as_failed_and_a_seed_counts_as_a_change()
    {
        await using var database = CreateDbContext();
        var store = new EfIngestionStore(database, _time);
        var collect = await store.StartRunAsync(IngestionRunKind.Collect, CancellationToken.None);
        var seed = await new EfIngestionStore(database, _time).StartRunAsync(IngestionRunKind.SeedCatalog, CancellationToken.None);
        var finished = await new EfIngestionStore(database, _time).StartRunAsync(IngestionRunKind.Reparse, CancellationToken.None);
        await new EfIngestionStore(database, _time).CompleteRunAsync(finished, new RunTally(), null, CancellationToken.None);

        Assert.Equal(2, await new EfIngestionStore(database, _time).CloseInterruptedRunsAsync(CancellationToken.None));

        var runs = await database.IngestionRuns.AsNoTracking().OrderBy(run => run.Id).ToListAsync();
        Assert.Equal(
            [(collect, IngestionRunStatus.Failed, false), (seed, IngestionRunStatus.Failed, true), (finished, IngestionRunStatus.Ok, false)],
            runs.Select(run => (run.Id, run.Status, run.ChangedData)));
        Assert.All(runs, run => Assert.NotNull(run.FinishedAt));
        Assert.Equal(seed, await CurrentVersionAsync());
        Assert.Equal(0, await store.CloseInterruptedRunsAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Atomic_units_of_two_processes_never_overlap()
    {
        var release = new TaskCompletionSource();
        var entered = new TaskCompletionSource();
        await using var first = CreateDbContext();
        await using var second = CreateDbContext();

        var holding = new EfIngestionStore(first, _time).ExecuteAtomicallyAsync(
            async _ =>
            {
                entered.SetResult();
                await release.Task;
                return true;
            },
            CancellationToken.None);
        await entered.Task;
        var secondEntered = false;
        var waiting = new EfIngestionStore(second, _time).ExecuteAtomicallyAsync(
            _ =>
            {
                secondEntered = true;
                return Task.FromResult(true);
            },
            CancellationToken.None);

        await Task.Delay(500);
        Assert.False(secondEntered);
        release.SetResult();
        await Task.WhenAll(holding, waiting).WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(secondEntered);
    }
}
