using DbdPatchRecap.Domain.Text;

namespace DbdPatchRecap.Worker.Commands;

/// <summary>
/// <c>[commande] [argument] [--Cle=valeur…]</c> : la commande vient en premier (<c>run</c> par défaut),
/// le reste est laissé à la configuration de l'hôte.
/// </summary>
internal sealed record WorkerCommandLine(WorkerCommand Command, string? FilePath, string[] HostArguments)
{
    public const string Usage = "Usage : DbdPatchRecap.Worker [run | ingest-once | import-file <chemin> | reparse | seed-catalog] [--Cle=valeur…]";

    public static bool TryParse(string[] args, out WorkerCommandLine commandLine, out string? error)
    {
        commandLine = new WorkerCommandLine(WorkerCommand.Run, null, args);
        error = null;
        if (args.Length == 0 || args[0].StartsWith('-'))
        {
            return true;
        }

        if (!EnumText.TryParse<WorkerCommand>(args[0], out var command))
        {
            error = $"Commande inconnue : '{args[0]}'.";
            return false;
        }

        if (command != WorkerCommand.ImportFile)
        {
            commandLine = new WorkerCommandLine(command, null, args[1..]);
            return true;
        }

        if (args.Length < 2 || args[1].StartsWith('-'))
        {
            error = "import-file attend le chemin du fichier à importer.";
            return false;
        }

        commandLine = new WorkerCommandLine(command, args[1], args[2..]);
        return true;
    }
}
