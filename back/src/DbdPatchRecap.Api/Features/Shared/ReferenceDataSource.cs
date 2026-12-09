namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>
/// <see cref="ReferenceData"/> de la version des données la plus récente, gardé hors du cache borné :
/// il sert toutes les requêtes et ne doit être ni évincé par les récaps ni rechargé après une période
/// creuse. Un seul chargement par version, dans sa propre portée : l'annulation d'une requête
/// n'interrompt pas celui qu'attendent les autres.
/// </summary>
internal sealed class ReferenceDataSource(IServiceScopeFactory scopes)
{
    private readonly Lock _gate = new();
    private Slot? _current;

    public async Task<ReferenceData> GetAsync(long dataVersion, CancellationToken cancellationToken)
    {
        Slot slot;
        lock (_gate)
        {
            // Une requête qui a lu une version plus ancienne pendant une ingestion reçoit la plus récente.
            if (_current is null || _current.DataVersion < dataVersion)
            {
                _current = new Slot(dataVersion, new Lazy<Task<ReferenceData>>(() => LoadAsync(dataVersion)));
            }

            slot = _current;
        }

        try
        {
            return await slot.Loading.Value.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception) when (slot.Loading.Value.IsFaulted)
        {
            lock (_gate)
            {
                if (ReferenceEquals(_current, slot))
                {
                    _current = null;
                }
            }

            throw;
        }
    }

    /// <summary>Oublie la version chargée (base remise à zéro par les tests d'intégration).</summary>
    internal void Reset()
    {
        lock (_gate)
        {
            _current = null;
        }
    }

    private async Task<ReferenceData> LoadAsync(long dataVersion)
    {
        await using var scope = scopes.CreateAsyncScope();
        var loader = scope.ServiceProvider.GetRequiredService<ReferenceDataLoader>();
        return await loader.LoadAsync(dataVersion, CancellationToken.None).ConfigureAwait(false);
    }

    private sealed record Slot(long DataVersion, Lazy<Task<ReferenceData>> Loading);
}
