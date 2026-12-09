using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace DbdPatchRecap.Infrastructure.Persistence;

/// <summary>Point d'entrée unique de la configuration Npgsql, partagé par les hôtes, la fabrique design-time et les tests.</summary>
public static class PersistenceSetup
{
    public const string ConnectionStringName = "Default";

    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options
            .UseNpgsql(Normalize(connectionString), npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory"))
            .UseSnakeCaseNamingConvention();
    }

    /// <summary>
    /// Le chiffrement GSS (Kerberos) n'est jamais utilisé : laissé à sa valeur par défaut (<c>Prefer</c>),
    /// Npgsql tente de charger libgssapi_krb5, absente des images, à chaque ouverture de connexion.
    /// Une valeur <c>Require</c> explicite est conservée.
    /// </summary>
    internal static string Normalize(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        if (builder.GssEncryptionMode == GssEncryptionMode.Prefer)
        {
            builder.GssEncryptionMode = GssEncryptionMode.Disable;
        }

        return builder.ConnectionString;
    }

    public static string ReadConnectionString(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new InvalidOperationException($"La chaîne de connexion ConnectionStrings:{ConnectionStringName} est absente.")
            : connectionString;
    }
}
