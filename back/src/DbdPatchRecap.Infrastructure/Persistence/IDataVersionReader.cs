namespace DbdPatchRecap.Infrastructure.Persistence;

/// <summary>Version des données servies : identifiant de la dernière exécution qui a modifié la base, 0 si aucune.</summary>
public interface IDataVersionReader
{
    Task<long> GetCurrentAsync(CancellationToken cancellationToken);
}
