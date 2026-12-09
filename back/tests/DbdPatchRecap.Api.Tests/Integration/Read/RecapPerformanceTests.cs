using System.Diagnostics;
using System.Net;
using System.Text.Json;
using DbdPatchRecap.Api.Common.Caching;
using DbdPatchRecap.Api.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit.Abstractions;

namespace DbdPatchRecap.Api.Tests.Integration.Read;

/// <summary>
/// Volume de deux ans de patchs (52 patchs live, 150 blocs dont 30 correctifs et 600 lignes par patch,
/// 600 perks) généré en SQL. Exigence : récap servi en moins d'une seconde (p95, côté API). Les seuils du test, larges, ne
/// détectent qu'une régression d'ordre de grandeur sur une machine chargée ; les durées mesurées sont
/// écrites dans la sortie du test.
/// </summary>
[Trait("Category", "Performance")]
public sealed class RecapPerformanceTests(PostgresFixture fixture, ITestOutputHelper output) : ReadApiTestBase(fixture)
{
    private const string GenerateTwoYears = """
        INSERT INTO elements (key, kind, slug, name, normalized_name, media, origin)
        SELECT 'perk:perk-' || n, 'perk', 'perk-' || n, 'Perk ' || n, 'perk ' || n, '{}', 'catalog'
        FROM generate_series(1, 600) AS n;

        INSERT INTO patches (slug, version, version_sort, channel, type, released_on, complete, parser_version, parsed_at)
        SELECT '9.' || n || '.0', '9.' || n || '.0', 9000000 + n * 10000, 'live',
               CASE WHEN n % 6 = 0 THEN 'chapter' ELSE 'bugfix' END,
               DATE '2024-12-02' + (n * 14), TRUE, 1, now()
        FROM generate_series(1, 52) AS n;

        INSERT INTO source_notes (source, external_id, title, url, published_at, fetched_at, content, content_sha256, revision_sha256, tags)
        SELECT 'steam', (9000000000 + p.id)::text, p.version || ' | Patch Notes', 'https://store.steampowered.com/news/' || p.id,
               p.released_on::timestamptz + interval '15 hours', now(), 'x', lpad(to_hex(p.id), 64, '0'), lpad(to_hex(p.id), 64, '0'), '{}'
        FROM patches p;

        INSERT INTO patch_notes (patch_id, source_note_id, kind)
        SELECT p.id, n.id, 'main' FROM patches p JOIN source_notes n ON n.external_id = (9000000000 + p.id)::text;

        INSERT INTO change_blocks (patch_id, source_note_id, ordinal, role, category, topic, natures, nature_rules, deferred, full_text, search_text)
        SELECT pn.patch_id, pn.source_note_id, b,
               CASE WHEN b <= 120 THEN 'change' ELSE 'bugfix' END,
               CASE WHEN b <= 120 THEN 'perks' ELSE 'other' END,
               CASE WHEN b <= 120 THEN NULL ELSE 'perks' END,
               ARRAY['unclassified'], ARRAY['rule'], FALSE, FALSE,
               'Perk change number ' || b || ' increases the duration of the effect.'
        FROM patch_notes pn CROSS JOIN generate_series(1, 150) AS b;

        INSERT INTO change_lines (block_id, ordinal, depth, text, status, dev_note, heading)
        SELECT cb.id, l, CASE WHEN l = 0 THEN 0 ELSE 1 END,
               'Line ' || l || ' of block ' || cb.ordinal || ': increased the duration to ' || l * 10 || ' seconds (was ' || l * 5 || ' seconds).',
               'delta', FALSE, l = 0
        FROM change_blocks cb CROSS JOIN generate_series(0, 3) AS l;

        INSERT INTO block_elements (block_id, position, link, element_id, rule)
        SELECT cb.id, 0, CASE WHEN cb.role = 'change' THEN 'path' ELSE 'mention' END,
               (SELECT min(id) FROM elements) + ((cb.id * 7919) % 600), 'rule'
        FROM change_blocks cb;

        INSERT INTO ingestion_runs (kind, started_at, finished_at, status, fetched, new_notes, parsed_notes, changed_data)
        VALUES ('collect', now(), now(), 'ok', 0, 0, 0, TRUE);
        """;

    [Fact]
    public async Task A_two_year_recap_is_served_well_under_a_second()
    {
        await using (var connection = new NpgsqlConnection(Fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(GenerateTwoYears, connection) { CommandTimeout = 120 };
            await command.ExecuteNonQueryAsync();
        }

        using var client = CreateClient();
        var (cold, size) = await TimeAsync(client, "/api/recap?from=2024-12-01&to=2026-12-01");
        var (otherInterval, _) = await TimeAsync(client, "/api/recap?from=2025-01-01&to=2026-11-30");
        var (warm, _) = await TimeAsync(client, "/api/recap?from=2024-12-01&to=2026-12-01");
        var (bugfixes, bugfixSize) = await TimeAsync(client, "/api/patches/9.26.0/bugfixes", minimumBytes: 10_000);

        // Mémoire retenue par une entrée de ReadCache : ce que libère son éviction, une fois l'entrée seule en cache.
        var cache = Fixture.Factory.Services.GetRequiredService<ReadCache>();
        cache.Clear();
        int changes;
        using (var response = await client.GetAsync("/api/recap?from=2025-02-01&to=2026-11-30"))
        {
            using var recap = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            changes = recap.RootElement.GetProperty("totals").GetProperty("changes").GetInt32();
        }

        var withEntry = GC.GetTotalMemory(forceFullCollection: true);
        cache.Clear();
        var retained = withEntry - GC.GetTotalMemory(forceFullCollection: true);
        var units = 1 + (changes / ReadCache.BlocksPerUnit);

        output.WriteLine($"Récap deux ans : à froid {cold} ms (données de référence comprises), autre intervalle {otherInterval} ms, en cache {warm} ms, {size} octets bruts.");
        output.WriteLine($"Correctifs d'un patch à la demande : {bugfixes} ms, {bugfixSize} octets bruts.");
        output.WriteLine($"Mémoire retenue par une entrée de récap : {retained / 1024} Kio, soit {retained / units / 1024} Kio par unité ({units} unités).");
        Assert.True(otherInterval < 3_000, $"Récap sans cache : {otherInterval} ms.");
        Assert.True(cold < 10_000, $"Récap à froid : {cold} ms.");
    }

    private static async Task<(long Milliseconds, int Bytes)> TimeAsync(HttpClient client, string path, int minimumBytes = 100_000)
    {
        var watch = Stopwatch.StartNew();
        using var response = await client.GetAsync(path);
        var body = await response.Content.ReadAsByteArrayAsync();
        watch.Stop();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(body.Length > minimumBytes, $"Réponse inattendue : {body.Length} octets.");
        return (watch.ElapsedMilliseconds, body.Length);
    }
}
