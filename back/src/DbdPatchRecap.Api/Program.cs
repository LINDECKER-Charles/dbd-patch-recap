using DbdPatchRecap.Api.Features;
using DbdPatchRecap.Api.Features.Elements;
using DbdPatchRecap.Api.Features.Meta;
using DbdPatchRecap.Api.Features.Patches;
using DbdPatchRecap.Api.Features.Recap;
using DbdPatchRecap.Api.Features.Search;
using DbdPatchRecap.Api.Hosting;
using DbdPatchRecap.Api.Hosting.Json;
using DbdPatchRecap.Infrastructure;
using Scalar.AspNetCore;

namespace DbdPatchRecap.Api;

/// <summary>API HTTP en lecture seule. Les migrations ne sont jamais appliquées ici (service <c>migrate</c>).</summary>
public sealed class Program
{
    private Program()
    {
    }

    private static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        AddServices(builder);
        var app = builder.Build();
        MapPipeline(app);
        app.LogStartup();
        app.Run();
    }

    private static void AddServices(WebApplicationBuilder builder)
    {
        builder.AddObservability();
        var services = builder.Services;
        var configuration = builder.Configuration;

        services.AddSingleton(TimeProvider.System);
        services.AddApiOptions(configuration);
        services.AddApiProblemDetails();
        services.AddApiJson();
        services.AddApiForwardedHeaders();
        services.AddApiCors(configuration);
        services.AddApiCompression();
        services.AddApiRateLimiting();
        services.AddRecapPersistence(configuration);
        services.AddReadFeatures();
        services.AddApiHealth(configuration);
        if (builder.Environment.IsDevelopment())
        {
            services.AddOpenApi();
        }
    }

    private static void MapPipeline(WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UseMiddleware<RequestLoggingMiddleware>();
        // Avant les pages d'erreur : les ProblemDetails écrits par celles-ci sont compressés aussi.
        app.UseResponseCompression();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseRouting();
        app.UseCors(CorsSetup.PolicyName);
        app.UseRateLimiter();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.MapApiHealth();
        var api = app.MapGroup("/api").RequireRateLimiting(RateLimitingSetup.PolicyName);
        api.MapMeta();
        api.MapPatches();
        api.MapRecap();
        api.MapElements();
        api.MapSearch();
    }
}
