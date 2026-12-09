using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DbdPatchRecap.Infrastructure.Persistence;

/// <summary>
/// Fabrique de l'outillage EF (<c>dotnet ef</c>, bundle de migrations). N'ouvre aucune connexion :
/// la chaîne n'est lue qu'à l'exécution du bundle, depuis <c>ConnectionStrings__Default</c>.
/// </summary>
internal sealed class RecapDbContextFactory : IDesignTimeDbContextFactory<RecapDbContext>
{
    private const string EnvironmentVariable = "ConnectionStrings__" + PersistenceSetup.ConnectionStringName;

    // Base locale de développement (compose.override.yaml) ; aucun secret.
    private const string LocalFallback = "Host=localhost;Port=55433;Database=dbd_recap;Username=dbd_recap;Password=dbd_recap_dev_local_only";

    public RecapDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(EnvironmentVariable);
        var options = new DbContextOptionsBuilder<RecapDbContext>();
        PersistenceSetup.Configure(options, string.IsNullOrWhiteSpace(connectionString) ? LocalFallback : connectionString);
        return new RecapDbContext(options.Options);
    }
}
