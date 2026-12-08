using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DbdPatchRecap.Api.Hosting;

/// <summary>
/// <c>/health/live</c> ne dépend de rien (sonde du conteneur : une coupure de la base ne doit pas
/// relancer l'API) ; <c>/health/ready</c> vérifie la base.
/// </summary>
internal static class HealthSetup
{
    private const string LiveTag = "live";
    private const string ReadyTag = "ready";

    public static IServiceCollection AddApiHealth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), tags: [LiveTag])
            .AddNpgSql(PersistenceSetup.ReadConnectionString(configuration), name: "postgres", tags: [ReadyTag]);
        return services;
    }

    public static IEndpointRouteBuilder MapApiHealth(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = check => check.Tags.Contains(LiveTag) });
        endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) });
        return endpoints;
    }
}
