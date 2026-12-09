using DbdPatchRecap.Api.Common.Caching;
using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace DbdPatchRecap.Api.Tests.Fixtures;

[Collection(IntegrationTestCollection.Name)]
public abstract class IntegrationTestBase(PostgresFixture fixture) : IAsyncLifetime
{
    protected PostgresFixture Fixture { get; } = fixture;

    public async Task InitializeAsync()
    {
        await Fixture.ResetAsync();
        // RESTART IDENTITY ramène la version des données à la même valeur d'un test à l'autre : les caches de l'API doivent repartir vides.
        Fixture.Factory.Services.GetRequiredService<ReadCache>().Clear();
        Fixture.Factory.Services.GetRequiredService<ReferenceDataSource>().Reset();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    internal RecapDbContext CreateDbContext() => Fixture.CreateDbContext();
}
