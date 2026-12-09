using DbdPatchRecap.Api.Tests.Fixtures;
using DbdPatchRecap.Infrastructure.Ingestion;
using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace DbdPatchRecap.Api.Tests.Integration.Collecte;

/// <summary>
/// La migration recalcule en SQL l'empreinte de révision des notes déjà archivées : elle doit être identique, octet pour
/// octet, à celle du code, sinon la collecte suivante prendrait chaque annonce pour une révision.
/// </summary>
public sealed class RevisionFingerprintMigrationTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private const string InitialSchema = "20261208131033_InitialSchema";

    [Fact]
    public async Task Existing_revisions_get_the_fingerprint_the_code_computes()
    {
        var name = $"migration_{Guid.NewGuid():N}";
        await ExecuteAsync(Fixture.ConnectionString, $"CREATE DATABASE {name}");
        var connectionString = new NpgsqlConnectionStringBuilder(Fixture.ConnectionString) { Database = name, Pooling = false }.ConnectionString;
        try
        {
            await using var database = Open(connectionString);
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(InitialSchema);

            // Titre à blanc final, saut de ligne et caractères hors ASCII : tout ce que btrim ou un encodage différent trahirait.
            (string Title, string Content)[] notes =
            [
                ("10.3.1 | Bugfix Patch ", "[list][*]Fixed « The Nurse » blink.\r\n[/list]"),
                ("Dead by Daylight — 2016", "Line one\nLine two ✓"),
            ];
            for (var index = 0; index < notes.Length; index++)
            {
                await database.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO source_notes (source, external_id, title, url, published_at, fetched_at, content, content_sha256, tags)
                    VALUES ('steam', {index.ToString(System.Globalization.CultureInfo.InvariantCulture)}, {notes[index].Title}, NULL, now(), now(), {notes[index].Content}, repeat('0', 64), ARRAY[]::text[])
                    """);
            }

            await migrator.MigrateAsync();

            var stored = await database.SourceNotes.OrderBy(note => note.ExternalId).Select(note => new { note.Title, note.Content, note.RevisionSha256 }).ToListAsync();
            Assert.Equal(notes.Select(note => EfIngestionStore.RevisionHash(note.Title, note.Content)), stored.Select(note => note.RevisionSha256));
            Assert.Empty(await database.Database.GetPendingMigrationsAsync());
        }
        finally
        {
            await ExecuteAsync(Fixture.ConnectionString, $"DROP DATABASE IF EXISTS {name} WITH (FORCE)");
        }
    }

    private static RecapDbContext Open(string connectionString)
    {
        var options = new DbContextOptionsBuilder<RecapDbContext>();
        PersistenceSetup.Configure(options, connectionString);
        return new RecapDbContext(options.Options);
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
