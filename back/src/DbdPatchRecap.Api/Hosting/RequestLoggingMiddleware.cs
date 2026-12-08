using System.Diagnostics;

namespace DbdPatchRecap.Api.Hosting;

/// <summary>
/// Une ligne par requête : méthode, gabarit de route (jamais les valeurs de la requête), statut,
/// durée. Les sondes de santé réussies ne sont pas journalisées.
/// </summary>
internal sealed class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await next(context).ConfigureAwait(false);
        }
        finally
        {
            var status = context.Response.StatusCode;
            var level = status >= 500 ? LogLevel.Error : status >= 400 ? LogLevel.Warning : LogLevel.Information;
            var healthProbe = status < 400 && context.Request.Path.StartsWithSegments("/health", StringComparison.Ordinal);
            if (!healthProbe && logger.IsEnabled(level))
            {
                var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "(aucune route)";
                var durationMs = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                RequestLog.Completed(logger, level, context.Request.Method, route, status, durationMs);
            }
        }
    }
}
