using Microsoft.Extensions.Options;

namespace DbdPatchRecap.Worker.Services;

/// <summary>Touche le fichier de battement toutes les 30 s, que la base et l'ingestion répondent ou non.</summary>
internal sealed class HeartbeatService(IOptions<WorkerOptions> options, TimeProvider timeProvider, ILogger<HeartbeatService> logger) : BackgroundService
{
    private static readonly TimeSpan Period = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var path = options.Value.HeartbeatPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            WorkerLog.HeartbeatDisabled(logger);
            return;
        }

        using var timer = new PeriodicTimer(Period, timeProvider);
        do
        {
            Touch(Path.GetFullPath(path));
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    private void Touch(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (File.Exists(path))
            {
                File.SetLastWriteTimeUtc(path, timeProvider.GetUtcNow().UtcDateTime);
            }
            else
            {
                File.WriteAllBytes(path, []);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            WorkerLog.HeartbeatFailed(logger, exception, path);
        }
    }
}
