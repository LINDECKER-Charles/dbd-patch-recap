using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace DbdPatchRecap.Api.Tests.Fixtures;

/// <summary>Un PostgreSQL 18 par collection, schéma appliqué par les migrations, tables vidées avant chaque test.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase("dbd_recap_tests")
        .WithUsername("dbd_recap")
        .WithPassword("dbd_recap")
        .WithCommand("-c", "autovacuum=off")
        .Build();

    private string _truncate = string.Empty;

    public string ConnectionString => _container.GetConnectionString();

    public RecapApiFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using (var database = CreateDbContext())
        {
            await database.Database.MigrateAsync();
        }

        _truncate = await BuildTruncateStatementAsync();
        Factory = new RecapApiFactory(ConnectionString);
    }

    public async Task DisposeAsync()
    {
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }

        await _container.DisposeAsync();
    }

    internal RecapDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<RecapDbContext>();
        PersistenceSetup.Configure(options, ConnectionString);
        return new RecapDbContext(options.Options);
    }

    public async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(_truncate, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<string> BuildTruncateStatementAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT string_agg(format('%I', tablename), ', ') FROM pg_tables WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'",
            connection);
        var tables = (string)(await command.ExecuteScalarAsync())!;
        return $"TRUNCATE TABLE {tables} RESTART IDENTITY CASCADE";
    }
}
