using DbdPatchRecap.Api.Options;

namespace DbdPatchRecap.Api.Hosting;

/// <summary>Liste explicite d'origines, jamais de joker ni d'identifiants : l'API est publique et en lecture seule.</summary>
internal static class CorsSetup
{
    public const string PolicyName = "recap";

    /// <summary>Front servi par nginx, <c>ng serve</c>, <c>ionic serve</c>, WebViews Capacitor.</summary>
    public static readonly string[] DevelopmentOrigins =
    [
        "http://localhost:4310",
        "http://localhost:4200",
        "http://localhost:8100",
        "http://localhost",
        "https://localhost",
        "capacitor://localhost",
        "ionic://localhost",
    ];

    public static IServiceCollection AddApiCors(this IServiceCollection services, IConfiguration configuration)
    {
        var configured = configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>()?.AllowedOrigins;
        var origins = ParseOrigins(configured);
        services.AddCors(options => options.AddPolicy(PolicyName, policy => policy
            .WithOrigins(origins.Length > 0 ? origins : DevelopmentOrigins)
            .WithMethods(HttpMethods.Get, HttpMethods.Head)
            .AllowAnyHeader()
            .SetPreflightMaxAge(TimeSpan.FromHours(1))));
        return services;
    }

    internal static string[] ParseOrigins(string? configured) =>
        string.IsNullOrWhiteSpace(configured)
            ? []
            : configured.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
