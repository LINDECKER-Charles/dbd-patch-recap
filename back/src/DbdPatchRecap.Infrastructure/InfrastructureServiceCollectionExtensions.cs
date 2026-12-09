using DbdPatchRecap.Infrastructure.Catalog;
using DbdPatchRecap.Infrastructure.Ingestion;
using DbdPatchRecap.Infrastructure.Persistence;
using DbdPatchRecap.Ingestion.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DbdPatchRecap.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>Contexte EF et lecture de la version des données : tout ce dont l'API a besoin.</summary>
    public static IServiceCollection AddRecapPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = PersistenceSetup.ReadConnectionString(configuration);
        services.AddDbContext<RecapDbContext>(options => PersistenceSetup.Configure(options, connectionString));
        services.AddScoped<IDataVersionReader, DataVersionReader>();
        return services;
    }

    /// <summary>Écritures de l'ingestion et chargement du référentiel : réservés au worker.</summary>
    public static IServiceCollection AddRecapIngestionStore(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IIngestionStore, EfIngestionStore>();
        services.AddScoped<CatalogSeeder>();
        return services;
    }
}
