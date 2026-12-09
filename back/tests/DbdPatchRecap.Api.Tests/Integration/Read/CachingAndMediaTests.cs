using System.Net;
using System.Text.Json;
using DbdPatchRecap.Api.Tests.Fixtures;
using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DbdPatchRecap.Api.Tests.Integration.Read;

public sealed class CachingAndMediaTests(PostgresFixture fixture) : ReadApiTestBase(fixture)
{
    [Theory]
    [InlineData("/api/meta")]
    [InlineData("/api/patches")]
    [InlineData("/api/patches/10.2.0")]
    [InlineData("/api/patches/10.2.1/bugfixes")]
    [InlineData("/api/recap?from=2026-09-01&to=2026-11-30")]
    [InlineData("/api/elements?kind=perk")]
    [InlineData("/api/elements/perk/sprint-burst")]
    [InlineData("/api/elements/perk/sprint-burst/net?from=2026-10-01&to=2026-10-31")]
    [InlineData("/api/search?q=sprint")]
    public async Task Reads_are_revalidated_by_a_weak_etag(string path)
    {
        await SeedAsync();
        using var client = CreateClient();

        using var first = await client.GetAsync(path);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.IfNoneMatch.Add(first.Headers.ETag!);
        using var second = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.True(first.Headers.ETag!.IsWeak);
        Assert.StartsWith("W/\"", first.Headers.GetValues("ETag").Single(), StringComparison.Ordinal);
        Assert.Equal("public, no-cache", first.Headers.CacheControl?.ToString());
        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        Assert.Equal(first.Headers.ETag, second.Headers.ETag);
        Assert.Empty(await second.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task An_error_never_becomes_a_304()
    {
        await SeedAsync();
        using var client = CreateClient();
        using var valid = await client.GetAsync("/api/patches");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/patches/99.0.0");
        request.Headers.IfNoneMatch.Add(valid.Headers.ETag!);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Null(response.Headers.ETag);
    }

    [Fact]
    public async Task A_data_change_moves_the_etag_and_refreshes_the_content()
    {
        await SeedAsync();
        using var client = CreateClient();
        using var before = await client.GetAsync("/api/patches");

        await using (var database = CreateDbContext())
        {
            database.Patches.Add(new Patch
            {
                Slug = "10.3.0",
                Version = "10.3.0",
                VersionSort = 10_030_000,
                Channel = Channel.Live,
                Type = PatchType.MidChapter,
                ReleasedOn = new DateOnly(2026, 11, 18),
                Complete = true,
                ParsedAt = DateTimeOffset.UtcNow,
            });
            database.IngestionRuns.Add(new IngestionRun { Kind = IngestionRunKind.Collect, StartedAt = DateTimeOffset.UtcNow, Status = IngestionRunStatus.Ok, ChangedData = true });
            await database.SaveChangesAsync();
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/patches");
        request.Headers.IfNoneMatch.Add(before.Headers.ETag!);
        using var after = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.NotEqual(before.Headers.ETag, after.Headers.ETag);
        Assert.Equal("10.3.0", (await ReadJsonAsync(after)).GetProperty("patches")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task Head_is_served_with_the_validators()
    {
        await SeedAsync();
        using var client = CreateClient();

        using var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/api/meta"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Le corps est omis par Kestrel ; TestServer le transmet, seuls statut et validateurs sont vérifiés ici.
        Assert.NotNull(response.Headers.ETag);
        Assert.Equal("public, no-cache", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Meta_describes_the_latest_patch_coverage_and_last_ingestion()
    {
        await SeedAsync();

        var meta = await GetJsonAsync("/api/meta");

        Assert.False(string.IsNullOrEmpty(meta.GetProperty("apiVersion").GetString()));
        Assert.Equal("10.2.2", meta.GetProperty("latestLive").GetProperty("id").GetString());
        Assert.Equal("hotfix", meta.GetProperty("latestLive").GetProperty("type").GetString());
        Assert.Equal(RecapDataset.FloorDate, meta.GetProperty("coverage").GetProperty("floorDate").GetString());
        Assert.Equal("ok", meta.GetProperty("lastIngestion").GetProperty("status").GetString());
        Assert.Equal("2026-11-03T18:01:00Z", meta.GetProperty("lastIngestion").GetProperty("at").GetString());
        Assert.False(meta.GetProperty("mediaEnabled").GetBoolean());
    }

    [Fact]
    public async Task Meta_on_an_empty_base_has_null_patch_and_ingestion()
    {
        var meta = await GetJsonAsync("/api/meta");

        Assert.Equal(JsonValueKind.Null, meta.GetProperty("latestLive").ValueKind);
        Assert.Equal(JsonValueKind.Null, meta.GetProperty("lastIngestion").ValueKind);
        Assert.Equal(JsonValueKind.Null, meta.GetProperty("coverage").GetProperty("floorDate").ValueKind);
    }

    [Fact]
    public async Task Images_are_null_everywhere_when_media_is_disabled()
    {
        await SeedAsync();

        var perks = await GetJsonAsync("/api/elements");
        var patches = await GetJsonAsync("/api/patches");
        var card = await GetJsonAsync("/api/elements/survivor/meg-thomas");

        Assert.All(perks.GetProperty("elements").EnumerateArray(), element => Assert.Equal(JsonValueKind.Null, element.GetProperty("icon").ValueKind));
        Assert.All(patches.GetProperty("patches").EnumerateArray(), patch => Assert.Equal(JsonValueKind.Null, patch.GetProperty("keyart").ValueKind));
        Assert.Equal(JsonValueKind.Null, card.GetProperty("media").GetProperty("portrait").ValueKind);
    }

    [Fact]
    public async Task Images_point_under_media_when_enabled()
    {
        await SeedAsync();
        await using var factory = Fixture.Factory.WithWebHostBuilder(builder => builder.UseSetting("Media:Enabled", "true"));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var perkResponse = await client.GetAsync("/api/elements/perk/sprint-burst");
        using var patchResponse = await client.GetAsync("/api/patches/10.2.0");
        var perk = await ReadJsonAsync(perkResponse);
        var patch = await ReadJsonAsync(patchResponse);
        using var metaResponse = await client.GetAsync("/api/meta");
        var meta = await ReadJsonAsync(metaResponse);
        using var recapResponse = await client.GetAsync("/api/recap?from=2026-09-01&to=2026-11-30");
        var facets = (await ReadJsonAsync(recapResponse)).GetProperty("facets").EnumerateArray().Select(facet => facet.GetProperty("element")).ToList();

        Assert.Equal("/media/05-perks/sprint-burst.png", perk.GetProperty("element").GetProperty("icon").GetProperty("url").GetString());
        Assert.Equal(JsonValueKind.Null, perk.GetProperty("element").GetProperty("icon").GetProperty("width").ValueKind);
        Assert.Equal("/media/07-chapitres/46-ashen-requiem/keyart.jpg", patch.GetProperty("patch").GetProperty("keyart").GetProperty("url").GetString());
        Assert.True(meta.GetProperty("mediaEnabled").GetBoolean());
        // Un propriétaire n'est cité dans les blocs que par un résumé sans icône : sa facette porte la référence complète.
        var owner = facets.Single(element => element.GetProperty("key").GetString() == "survivor:meg-thomas");
        Assert.Equal("/media/02-survivants/meg-thomas/portrait.png", owner.GetProperty("icon").GetProperty("url").GetString());
        Assert.Equal("/media/05-perks/sprint-burst.png", facets.Single(element => element.GetProperty("key").GetString() == "perk:sprint-burst").GetProperty("icon").GetProperty("url").GetString());

        using var defaultClient = CreateClient();
        using var disabled = await defaultClient.GetAsync("/api/elements/perk/sprint-burst");
        Assert.NotEqual(disabled.Headers.ETag, perkResponse.Headers.ETag);
    }

    [Fact]
    public async Task Rate_limited_requests_answer_429_with_the_contract_code()
    {
        await using var factory = Fixture.Factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimit:PermitLimit", "1"));
        using var client = factory.CreateClient();

        using var first = await client.GetAsync("/api/meta");
        using var second = await client.GetAsync("/api/meta");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        var problem = await ReadJsonAsync(second);
        Assert.Equal("rate-limited", problem.GetProperty("code").GetString());
        Assert.Equal("https://tools.ietf.org/html/rfc6585#section-4", problem.GetProperty("type").GetString());
        Assert.Equal("Too Many Requests", problem.GetProperty("title").GetString());
        Assert.Equal(429, problem.GetProperty("status").GetInt32());
        Assert.NotNull(second.Headers.RetryAfter);
    }
}
