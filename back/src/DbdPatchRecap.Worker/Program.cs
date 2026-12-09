using DbdPatchRecap.Infrastructure;
using DbdPatchRecap.Ingestion;
using DbdPatchRecap.Ingestion.Runs;
using DbdPatchRecap.Worker;
using DbdPatchRecap.Worker.Commands;
using DbdPatchRecap.Worker.Services;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

if (!WorkerCommandLine.TryParse(args, out var commandLine, out var usageError))
{
    await Console.Error.WriteLineAsync($"{usageError}{Environment.NewLine}{WorkerCommandLine.Usage}").ConfigureAwait(false);
    return (int)ExitCode.Usage;
}

if (commandLine.Command == WorkerCommand.ImportFile && !File.Exists(commandLine.FilePath))
{
    await Console.Error.WriteLineAsync($"Fichier introuvable : {commandLine.FilePath}").ConfigureAwait(false);
    return (int)ExitCode.Usage;
}

var builder = Host.CreateApplicationBuilder(commandLine.HostArguments);
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(options =>
{
    options.SingleLine = true;
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ ";
    options.ColorBehavior = LoggerColorBehavior.Disabled;
});

var services = builder.Services;
services.AddSingleton(TimeProvider.System);
services.AddOptions<WorkerOptions>().Bind(builder.Configuration.GetSection(WorkerOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
services.AddOptions<IngestionOptions>().Bind(builder.Configuration.GetSection(IngestionOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
services.AddRecapPersistence(builder.Configuration);
services.AddRecapIngestionStore();
services.AddRecapIngestionPipeline();
services.AddScoped<RunJournal>();
services.AddSingleton<DatabaseReadiness>();
services.AddSingleton<CommandExecutor>();

if (commandLine.Command == WorkerCommand.Run)
{
    services.AddHostedService<HeartbeatService>();
    services.AddHostedService<IngestionScheduler>();
    await builder.Build().RunAsync().ConfigureAwait(false);
    return (int)ExitCode.Success;
}

using var host = builder.Build();
await host.StartAsync().ConfigureAwait(false);
var stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
var attempts = host.Services.GetRequiredService<IOptions<WorkerOptions>>().Value.DatabaseAttempts;

var exitCode = await host.Services.GetRequiredService<DatabaseReadiness>().WaitAsync(attempts, stopping).ConfigureAwait(false)
    ? await host.Services.GetRequiredService<CommandExecutor>().ExecuteAsync(commandLine.Command, commandLine.FilePath, stopping).ConfigureAwait(false)
    : ExitCode.DatabaseUnavailable;

await host.StopAsync(CancellationToken.None).ConfigureAwait(false);
return (int)exitCode;
