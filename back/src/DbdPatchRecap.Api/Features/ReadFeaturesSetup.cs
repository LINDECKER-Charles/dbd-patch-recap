using DbdPatchRecap.Api.Common.Caching;
using DbdPatchRecap.Api.Features.Elements;
using DbdPatchRecap.Api.Features.Patches;
using DbdPatchRecap.Api.Features.Recap;
using DbdPatchRecap.Api.Features.Search;
using DbdPatchRecap.Api.Features.Shared;

namespace DbdPatchRecap.Api.Features;

internal static class ReadFeaturesSetup
{
    /// <summary>Services de lecture : singletons sans état de requête, le reste par requête (partage du <c>RecapDbContext</c>).</summary>
    public static IServiceCollection AddReadFeatures(this IServiceCollection services)
    {
        services.AddSingleton<ReadCache>();
        services.AddSingleton<ImageRefFactory>();
        services.AddSingleton(_ => GameIconIndex.Load());
        services.AddSingleton<CoverageReader>();
        services.AddSingleton<ReferenceDataSource>();

        services.AddScoped<DataVersionAccessor>();
        services.AddScoped<ReferenceDataLoader>();
        services.AddScoped<ReadContext>();
        services.AddScoped<BlockReader>();
        services.AddScoped<RecapService>();
        services.AddScoped<RecapContentReader>();
        services.AddScoped<PatchDetailService>();
        services.AddScoped<ElementLocator>();
        services.AddScoped<ElementStateReader>();
        services.AddScoped<ElementDetailService>();
        services.AddScoped<NetStateService>();
        services.AddScoped<SearchService>();
        return services;
    }
}
