using DbdPatchRecap.Api.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Api.Tests.Integration;

public sealed class SchemaTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task The_migration_installs_the_search_extensions()
    {
        await using var database = CreateDbContext();

        var extensions = await database.Database
            .SqlQueryRaw<string>("SELECT extname AS \"Value\" FROM pg_extension")
            .ToListAsync();

        Assert.Contains("pg_trgm", extensions);
        Assert.Contains("unaccent", extensions);
    }

    [Fact]
    public async Task The_model_matches_the_applied_migrations()
    {
        await using var database = CreateDbContext();

        Assert.Empty(await database.Database.GetPendingMigrationsAsync());
        Assert.False(database.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Search_columns_are_indexed_for_trigrams_and_full_text()
    {
        await using var database = CreateDbContext();

        var indexes = await database.Database
            .SqlQueryRaw<string>("SELECT indexdef AS \"Value\" FROM pg_indexes WHERE schemaname = 'public'")
            .ToListAsync();

        Assert.Contains(indexes, definition => definition.Contains("USING gin (normalized_name gin_trgm_ops)", StringComparison.Ordinal));
        Assert.Contains(indexes, definition => definition.Contains("USING gin (normalized gin_trgm_ops)", StringComparison.Ordinal));
        Assert.Contains(indexes, definition => definition.Contains("USING gin (search_vector)", StringComparison.Ordinal));
    }
}
