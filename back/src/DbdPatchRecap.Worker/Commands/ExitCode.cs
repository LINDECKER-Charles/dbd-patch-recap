namespace DbdPatchRecap.Worker.Commands;

internal enum ExitCode
{
    Success = 0,
    Failure = 1,
    Usage = 2,

    /// <summary>Commande sans implémentation enregistrée.</summary>
    Unavailable = 3,

    /// <summary>Base injoignable après toutes les tentatives.</summary>
    DatabaseUnavailable = 4,
}
