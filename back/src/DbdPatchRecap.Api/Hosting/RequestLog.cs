namespace DbdPatchRecap.Api.Hosting;

internal static partial class RequestLog
{
    [LoggerMessage(EventId = 1000, Level = LogLevel.Information, Message = "dbd-recap-api {Version} démarrée ({Environment}).")]
    public static partial void Started(ILogger logger, string version, string environment);

    [LoggerMessage(EventId = 2000, Message = "{Method} {Route} -> {Status} en {DurationMs} ms")]
    public static partial void Completed(ILogger logger, LogLevel level, string method, string route, int status, long durationMs);
}
