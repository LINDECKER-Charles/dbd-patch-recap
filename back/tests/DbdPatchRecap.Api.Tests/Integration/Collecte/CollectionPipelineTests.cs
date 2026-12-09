using DbdPatchRecap.Api.Tests.Fixtures;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Ingestion;
using DbdPatchRecap.Infrastructure.Persistence;
using DbdPatchRecap.Ingestion;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Runs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace DbdPatchRecap.Api.Tests.Integration.Collecte;

/// <summary>Collecte de bout en bout sur PostgreSQL : archive et rejeu d'une exécution sont validés ensemble ou pas du tout.</summary>
public sealed class CollectionPipelineTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTimeOffset Day = new(2026, 11, 2, 18, 0, 0, TimeSpan.Zero);

    private static readonly IngestionOptions Settings = new() { HistoryFloor = DateOnly.FromDateTime(Day.UtcDateTime), HistoryPageSize = 2, RecentCount = 5 };

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));

    /// <summary>Une commande <c>ingest-once</c> dans sa propre portée, comme le worker.</summary>
    private async Task<Exception?> CollectAsync(ISteamNewsClient steam, Func<IIngestionStore, IIngestionStore>? decorate = null, INoteParser? parser = null)
    {
        await using var database = CreateDbContext();
        var store = decorate is null ? new EfIngestionStore(database, _time) : decorate(new EfIngestionStore(database, _time));
        var pipeline = new IngestionPipeline(steam, store, parser ?? new NoteParser(), Microsoft.Extensions.Options.Options.Create(Settings), NullLogger<IngestionPipeline>.Instance);
        _time.Advance(TimeSpan.FromMinutes(1));
        return await Record.ExceptionAsync(() => new RunJournal(store).ExecuteAsync(IngestionRunKind.Collect, pipeline.CollectAsync, CancellationToken.None));
    }

    private async Task<IngestionRunSnapshot> LastRunAsync()
    {
        await using var database = CreateDbContext();
        var run = await database.IngestionRuns.OrderByDescending(stored => stored.Id).FirstAsync();
        return new IngestionRunSnapshot(run.Status, run.NewNotes, run.ParsedNotes, run.ChangedData);
    }

    private async Task<List<string>> PatchSlugsAsync()
    {
        await using var database = CreateDbContext();
        return await database.Patches.OrderBy(patch => patch.VersionSort).Select(patch => patch.Slug).ToListAsync();
    }

    [Fact]
    public async Task A_replay_that_fails_after_archiving_leaves_nothing_and_the_next_collect_replays()
    {
        var steam = new FakeSteam(CollecteNotes.Bugfix("201", "10.3.1", Day));

        var failure = await CollectAsync(steam, store => new FailingReplayStore(store));

        Assert.IsType<IOException>(failure);
        await using (var database = CreateDbContext())
        {
            Assert.Equal(0, await database.SourceNotes.CountAsync());
            Assert.Equal(0, await database.ChangeBlocks.CountAsync());
            Assert.Equal(0L, await new DataVersionReader(database).GetCurrentAsync(CancellationToken.None));
        }

        Assert.Equal(new IngestionRunSnapshot(IngestionRunStatus.Failed, 0, 0, false), await LastRunAsync());

        Assert.Null(await CollectAsync(steam));

        Assert.Equal(["10.3.1"], await PatchSlugsAsync());
        Assert.Equal(new IngestionRunSnapshot(IngestionRunStatus.Ok, 1, 1, true), await LastRunAsync());
    }

    [Fact]
    public async Task A_note_that_always_fails_analysis_is_not_replayed_every_hour()
    {
        var steam = new FakeSteam(CollecteNotes.Bugfix("211", "10.3.1", Day), CollecteNotes.Bugfix("212", "10.3.2", Day.AddDays(1)));
        var parser = new RejectingParser("10.3.2 | Bugfix Patch");

        Assert.IsType<InvalidOperationException>(await CollectAsync(steam, parser: parser));
        Assert.Equal(new IngestionRunSnapshot(IngestionRunStatus.Failed, 2, 1, true), await LastRunAsync());
        Assert.Equal(["10.3.1"], await PatchSlugsAsync());

        Assert.Null(await CollectAsync(steam, parser: parser));

        Assert.Equal(new IngestionRunSnapshot(IngestionRunStatus.Ok, 0, 0, false), await LastRunAsync());
    }

    [Fact]
    public async Task New_rules_that_cannot_read_an_old_note_keep_its_patch_without_replaying_every_hour()
    {
        var steam = new FakeSteam(CollecteNotes.Bugfix("251", "10.3.1", Day), CollecteNotes.Bugfix("252", "10.3.2", Day.AddDays(1)));
        Assert.Null(await CollectAsync(steam));
        var newRules = new RejectingParser("10.3.2 | Bugfix Patch", versionOffset: 1);

        Assert.IsType<InvalidOperationException>(await CollectAsync(steam, parser: newRules));
        Assert.Equal(new IngestionRunSnapshot(IngestionRunStatus.Failed, 0, 1, true), await LastRunAsync());
        Assert.Equal(["10.3.1", "10.3.2"], await PatchSlugsAsync());

        Assert.Null(await CollectAsync(steam, parser: newRules));

        Assert.Equal(new IngestionRunSnapshot(IngestionRunStatus.Ok, 0, 0, false), await LastRunAsync());
    }

    [Fact]
    public async Task A_retitled_announcement_is_a_new_revision_and_is_replayed()
    {
        var original = CollecteNotes.Bugfix("221", "10.3.1", Day);
        Assert.Null(await CollectAsync(new FakeSteam(original)));

        Assert.Null(await CollectAsync(new FakeSteam(original with { Title = "10.3.2 | Bugfix Patch" })));

        Assert.Equal(["10.3.2"], await PatchSlugsAsync());
        Assert.Equal(new IngestionRunSnapshot(IngestionRunStatus.Ok, 1, 1, true), await LastRunAsync());

        Assert.Null(await CollectAsync(new FakeSteam(original)));

        Assert.Equal(["10.3.1"], await PatchSlugsAsync());
        await using var database = CreateDbContext();
        Assert.Equal(2, await database.SourceNotes.CountAsync());
    }

    [Fact]
    public async Task Collect_takes_the_whole_history_until_the_archive_reaches_the_floor()
    {
        var feed = Enumerable.Range(0, 5).Select(day => CollecteNotes.Bugfix($"23{day}", $"10.3.{day}", Day.AddDays(day))).ToArray();
        await using (var database = CreateDbContext())
        {
            // Archive partielle (import d'un extrait, reprise tronquée d'une version antérieure) : seule la plus récente.
            await new EfIngestionStore(database, _time).ArchiveAsync(feed[^1], CancellationToken.None);
        }

        var steam = new FakeSteam(feed);
        Assert.Null(await CollectAsync(steam));

        Assert.All(steam.Calls, call => Assert.Equal(Settings.HistoryPageSize, call.Count));
        Assert.True(steam.Calls.Count > 1);
        Assert.Equal(new IngestionRunSnapshot(IngestionRunStatus.Ok, 4, 5, true), await LastRunAsync());

        var recent = new FakeSteam(feed);
        Assert.Null(await CollectAsync(recent));

        Assert.Equal((null, Settings.RecentCount), Assert.Single(recent.Calls));
    }

    [Fact]
    public async Task A_truncated_history_archives_nothing()
    {
        var steam = new TruncatedSteam(Enumerable.Range(0, 5).Select(day => CollecteNotes.Bugfix($"24{day}", $"10.3.{day}", Day.AddDays(day))).ToArray());

        Assert.IsType<InvalidDataException>(await CollectAsync(steam));

        await using var database = CreateDbContext();
        Assert.Equal(0, await database.SourceNotes.CountAsync());
    }

    private sealed record IngestionRunSnapshot(IngestionRunStatus Status, int NewNotes, int ParsedNotes, bool ChangedData);

    /// <summary>Panne après l'écriture des données dérivées (base coupée, processus arrêté pendant le rejeu).</summary>
    private sealed class FailingReplayStore(IIngestionStore inner) : DelegatingIngestionStore(inner)
    {
        public override async Task ReplaceArchiveDerivedAsync(int parserVersion, IReadOnlyList<ParsedNote> notes, CancellationToken cancellationToken)
        {
            await base.ReplaceArchiveDerivedAsync(parserVersion, notes, cancellationToken);
            throw new IOException("Connexion à la base perdue pendant le rejeu.");
        }
    }

    /// <summary>Analyse qui échoue toujours pour un titre donné, comme une règle qui ne sait pas lire une note.</summary>
    private sealed class RejectingParser(string title, int versionOffset = 0) : INoteParser
    {
        private readonly NoteParser _parser = new();

        public int Version => _parser.Version + versionOffset;

        public ParsedNote Parse(ArchivedNote note, ParseContext context) =>
            note.Title == title ? throw new InvalidOperationException("Note illisible.") : _parser.Parse(note, context) with { ParserVersion = Version };
    }

    /// <summary>Reprise d'historique dont la deuxième page revient vide à tort.</summary>
    private sealed class TruncatedSteam(params RawNote[] feed) : ISteamNewsClient
    {
        private readonly FakeSteam _steam = new(feed);

        public Task<IReadOnlyList<RawNote>> GetAnnouncementsAsync(DateTimeOffset? before, int count, CancellationToken cancellationToken) =>
            before is null ? _steam.GetAnnouncementsAsync(before, count, cancellationToken) : Task.FromResult<IReadOnlyList<RawNote>>([]);
    }
}
