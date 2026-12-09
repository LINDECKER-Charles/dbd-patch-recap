using DbdPatchRecap.Api.Options;
using Microsoft.Extensions.Logging.Console;

namespace DbdPatchRecap.Api.Hosting;

/// <summary>Journaux en texte sur la console, une ligne par événement, horodatage UTC (collecte json-file de l'hôte).</summary>
internal static class ObservabilitySetup
{
    public static WebApplicationBuilder AddObservability(this WebApplicationBuilder builder)
    {
        builder.Logging.ClearProviders();
        builder.Logging.AddSimpleConsole(options =>
        {
            options.SingleLine = true;
            options.UseUtcTimestamp = true;
            options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ ";
            options.ColorBehavior = LoggerColorBehavior.Disabled;
        });
        // Un journal par requête est écrit par RequestLoggingMiddleware, avec le gabarit de route et non l'URL réelle.
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.None);
        builder.Services.Configure<ExceptionHandlerOptions>(options => options.SuppressDiagnosticsCallback = _ => true);
        return builder;
    }

    public static void LogStartup(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ObservabilityOptions>>().Value;
        RequestLog.Started(app.Logger, options.Version, options.Environment);
    }
}
