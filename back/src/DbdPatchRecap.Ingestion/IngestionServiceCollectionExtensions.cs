using System.Net.Http.Headers;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Steam;
using DbdPatchRecap.Ingestion.Titles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace DbdPatchRecap.Ingestion;

public static class IngestionServiceCollectionExtensions
{
    /// <summary>
    /// Pipeline d'ingestion et client Steam typé. Le magasin (<see cref="IIngestionStore"/>) est fourni par
    /// l'infrastructure, les options <see cref="IngestionOptions"/> par l'hôte.
    /// </summary>
    public static IServiceCollection AddRecapIngestionPipeline(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<INoteParser, NoteParser>();
        services.TryAddSingleton<ITitleClassifier, TitleClassifier>();
        services.TryAddScoped<IIngestionPipeline, IngestionPipeline>();
        services.AddHttpClient<ISteamNewsClient, SteamNewsClient>((provider, http) =>
        {
            var options = provider.GetRequiredService<IOptions<IngestionOptions>>().Value;
            http.BaseAddress = options.SteamApiBaseUrl;
            http.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
            http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            // Le délai est appliqué par tentative dans le client, pour que les nouvelles tentatives aient le leur.
            http.Timeout = Timeout.InfiniteTimeSpan;
        });
        return services;
    }
}
