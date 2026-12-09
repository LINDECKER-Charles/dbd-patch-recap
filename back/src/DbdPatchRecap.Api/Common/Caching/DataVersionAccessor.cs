using DbdPatchRecap.Infrastructure.Persistence;

namespace DbdPatchRecap.Api.Common.Caching;

/// <summary>Version des données lue une seule fois par requête, avant toute lecture : l'ETag et les clés de cache en dérivent.</summary>
internal sealed class DataVersionAccessor(IDataVersionReader reader)
{
    private long? _version;

    public async ValueTask<long> GetAsync(CancellationToken cancellationToken) =>
        _version ??= await reader.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
}
