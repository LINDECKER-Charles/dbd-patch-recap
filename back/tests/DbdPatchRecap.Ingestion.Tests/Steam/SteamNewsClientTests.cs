using System.Net;
using System.Text;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Steam;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace DbdPatchRecap.Ingestion.Tests.Steam;

public sealed class SteamNewsClientTests
{
    private const string Page = """
        {"appnews":{"appid":381210,"newsitems":[
          {"gid":"2","title":"10.3.1 | Bugfix Patch","url":"https://example.test/2","contents":"[list][*]Fixed.[/list]","feedname":"steam_community_announcements","date":1764590400,"tags":["patchnotes"]},
          {"gid":"3","title":"Press","url":"https://example.test/3","contents":"x","feedname":"press","date":1764590000}
        ]}}
        """;

    [Fact]
    public async Task Request_asks_for_full_announcements_before_the_end_date()
    {
        var handler = new ScriptedHandler(_ => Json(Page));
        var client = Client(handler, new FakeTimeProvider());

        var notes = await client.GetAnnouncementsAsync(DateTimeOffset.FromUnixTimeSeconds(1_700_000_000), 50, CancellationToken.None);

        var note = Assert.Single(notes);
        Assert.Equal(("2", SourceKind.Steam, "10.3.1 | Bugfix Patch"), (note.ExternalId, note.Source, note.Title));
        var query = handler.Requests.Single().RequestUri!.Query;
        Assert.Contains("appid=381210", query, StringComparison.Ordinal);
        Assert.Contains("count=50", query, StringComparison.Ordinal);
        Assert.Contains("maxlength=0", query, StringComparison.Ordinal);
        Assert.Contains("feeds=steam_community_announcements", query, StringComparison.Ordinal);
        Assert.Contains("enddate=1700000000", query, StringComparison.Ordinal);
        Assert.Equal("DbdPatchRecap-tests/1.0", handler.Requests.Single().Headers.UserAgent.ToString());
    }

    [Fact]
    public async Task Transient_failures_are_retried_with_backoff_and_retry_after()
    {
        var time = new FakeTimeProvider();
        var responses = new Queue<Func<HttpResponseMessage>>(
        [
            () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            () =>
            {
                var throttled = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                throttled.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
                return throttled;
            },
            () => Json(Page),
        ]);
        var handler = new ScriptedHandler(_ => responses.Dequeue()());
        var client = Client(handler, time);

        var start = time.GetUtcNow();
        var pending = client.GetAnnouncementsAsync(null, 10, CancellationToken.None);
        var waited = await AdvanceUntilAsync(time, pending);

        Assert.Single(await pending);
        // Au moins 2 s de délai exponentiel puis les 30 s de Retry-After ; la borne haute absorbe l'horloge pas à pas.
        Assert.InRange(waited, TimeSpan.FromSeconds(32), TimeSpan.FromSeconds(90));
        Assert.Equal(waited, time.GetUtcNow() - start);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task A_retry_after_beyond_the_cap_fails_at_once_instead_of_suspending_the_service()
    {
        var handler = new ScriptedHandler(_ =>
        {
            var throttled = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            throttled.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromHours(6));
            return throttled;
        });

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => Client(handler, new FakeTimeProvider()).GetAnnouncementsAsync(null, 10, CancellationToken.None));

        Assert.Equal(HttpStatusCode.TooManyRequests, error.StatusCode);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Exponential_backoff_is_capped()
    {
        var time = new FakeTimeProvider();
        var responses = new Queue<Func<HttpResponseMessage>>(
        [
            () => new HttpResponseMessage(HttpStatusCode.BadGateway),
            () => new HttpResponseMessage(HttpStatusCode.BadGateway),
            () => Json(Page),
        ]);
        var handler = new ScriptedHandler(_ => responses.Dequeue()());
        var client = Client(handler, time, new IngestionOptions { RetryBaseDelay = TimeSpan.FromSeconds(20), MaxRetryDelay = TimeSpan.FromSeconds(25), MaxAttempts = 4 });

        var pending = client.GetAnnouncementsAsync(null, 10, CancellationToken.None);
        var waited = await AdvanceUntilAsync(time, pending);

        Assert.Single(await pending);
        // 20 s puis 25 s (40 s plafonnés) ; la borne haute absorbe l'horloge pas à pas.
        Assert.InRange(waited, TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(50));
    }

    [Fact]
    public async Task A_connection_cut_while_reading_the_body_is_retried()
    {
        var time = new FakeTimeProvider();
        var responses = new Queue<Func<HttpResponseMessage>>(
        [
            () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new CutStream()) },
            () => Json(Page),
        ]);
        var handler = new ScriptedHandler(_ => responses.Dequeue()());

        var pending = Client(handler, time).GetAnnouncementsAsync(null, 10, CancellationToken.None);
        await AdvanceUntilAsync(time, pending);

        Assert.Single(await pending);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Permanent_failure_is_not_retried()
    {
        var handler = new ScriptedHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => Client(handler, new FakeTimeProvider()).GetAnnouncementsAsync(null, 10, CancellationToken.None));

        Assert.Equal(HttpStatusCode.Forbidden, error.StatusCode);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task History_pages_back_in_time_until_no_new_announcement()
    {
        var notes = Enumerable.Range(1, 5).Select(index => Raw(index.ToString(System.Globalization.CultureInfo.InvariantCulture), 1000 + (index * 10))).ToList();
        var source = new PagedSource(notes);

        var history = await SteamHistory.FetchAllAsync(source, pageSize: 2, maxPages: 10, Floor, CancellationToken.None);

        Assert.Equal(["1", "2", "3", "4", "5"], history.Select(note => note.ExternalId).Order());
        Assert.Equal([null, 1040L, 1030L, 1020L, 1010L], source.Bounds.Select(bound => bound?.ToUnixTimeSeconds()));
    }

    [Fact]
    public async Task A_history_cut_short_by_an_empty_page_is_rejected()
    {
        // Une annonce tous les dix jours, la plus ancienne le 1970-01-11 ; la deuxième page revient vide.
        var notes = Enumerable.Range(1, 5).Select(index => Raw(index.ToString(System.Globalization.CultureInfo.InvariantCulture), index * 10 * 86_400)).ToList();
        var source = new PagedSource(notes) { EmptyFromPage = 2 };

        var error = await Assert.ThrowsAsync<InvalidDataException>(() => SteamHistory.FetchAllAsync(source, pageSize: 2, maxPages: 10, new DateOnly(1970, 1, 11), CancellationToken.None));

        Assert.Contains("1970-02-10", error.Message, StringComparison.Ordinal);
        Assert.Equal(2, source.Bounds.Count);
    }

    [Fact]
    public async Task An_empty_history_is_rejected()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => SteamHistory.FetchAllAsync(new PagedSource([]), pageSize: 2, maxPages: 10, Floor, CancellationToken.None));
    }

    [Theory]
    [InlineData("2016-02-04T19:20:49Z", true)]
    [InlineData("2016-02-05T00:00:00Z", false)]
    [InlineData(null, false)]
    public void The_archive_reaches_the_floor_by_utc_date(string? oldest, bool expected) =>
        Assert.Equal(expected, SteamHistory.Reaches(oldest is null ? null : DateTimeOffset.Parse(oldest, System.Globalization.CultureInfo.InvariantCulture), new DateOnly(2016, 2, 4)));

    [Fact]
    public void Auto_migrated_copy_is_discarded_for_the_original()
    {
        var original = Raw("10", 500) with { Title = "7.0.0 | End Transmission " };
        var copy = Raw("9", 400) with { Title = "7.0.0 | End Transmission", Tags = ["auto_migrated"] };

        var group = Assert.Single(SteamDuplicates.Group([copy, original]));

        Assert.Equal("10", group.Kept.ExternalId);
        Assert.Equal(["9"], group.Discarded);
    }

    // Les notes de test datent de 1970 : le plancher de la reprise d'historique est ramené à cette date.
    private static readonly DateOnly Floor = new(1970, 1, 1);

    private static SteamNewsClient Client(HttpMessageHandler handler, TimeProvider time, IngestionOptions? settings = null) =>
        new(
            new HttpClient(handler) { BaseAddress = new Uri("https://steam.test/"), DefaultRequestHeaders = { { "User-Agent", "DbdPatchRecap-tests/1.0" } } },
            Options.Create(settings ?? new IngestionOptions { RetryBaseDelay = TimeSpan.FromSeconds(2), MaxAttempts = 4 }),
            time);

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static RawNote Raw(string id, long seconds) =>
        new(SourceKind.Steam, id, $"Note {id}", null, DateTimeOffset.FromUnixTimeSeconds(seconds), "[list][*]Fixed.[/list]", []);

    /// <summary>Avance l'horloge seconde par seconde jusqu'à la fin de l'appel ; renvoie le temps simulé écoulé.</summary>
    private static async Task<TimeSpan> AdvanceUntilAsync(FakeTimeProvider time, Task pending)
    {
        var elapsed = TimeSpan.Zero;
        for (var step = 0; !pending.IsCompleted && step < 600; step++)
        {
            await Task.Delay(5, CancellationToken.None);
            if (!pending.IsCompleted)
            {
                time.Advance(TimeSpan.FromSeconds(1));
                elapsed += TimeSpan.FromSeconds(1);
            }
        }

        Assert.True(pending.IsCompleted);
        return elapsed;
    }

    private sealed class ScriptedHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Requests)
            {
                Requests.Add(request);
            }

            return Task.FromResult(respond(request));
        }
    }

    /// <summary>Steam : les plus récentes d'abord, <c>enddate</c> inclusif ; peut simuler une page vide anormale.</summary>
    private sealed class PagedSource(IReadOnlyList<RawNote> notes) : ISteamNewsClient
    {
        public List<DateTimeOffset?> Bounds { get; } = [];

        /// <summary>Rang (à partir de 1) de la première page renvoyée vide alors que des annonces plus anciennes existent.</summary>
        public int? EmptyFromPage { get; init; }

        public Task<IReadOnlyList<RawNote>> GetAnnouncementsAsync(DateTimeOffset? before, int count, CancellationToken cancellationToken)
        {
            Bounds.Add(before);
            IReadOnlyList<RawNote> page = Bounds.Count >= EmptyFromPage
                ? []
                : [.. notes.Where(note => before is null || note.PublishedAt <= before).OrderByDescending(note => note.PublishedAt).Take(count)];
            return Task.FromResult(page);
        }
    }

    /// <summary>Corps dont la lecture est coupée par le serveur, comme un flux de 10 Mo interrompu.</summary>
    private sealed class CutStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new HttpIOException(HttpRequestError.ResponseEnded, "Connexion coupée pendant la lecture du corps.");

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            throw new HttpIOException(HttpRequestError.ResponseEnded, "Connexion coupée pendant la lecture du corps.");
    }
}
