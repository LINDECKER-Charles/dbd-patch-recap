using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;

namespace DbdPatchRecap.Api.Common.Caching;

/// <summary>
/// Cache mémoire propre à l'API, borné en unités de taille (une unité vaut environ cent blocs servis,
/// environ 190 Kio mesurés par <c>RecapPerformanceTests</c> ; 400 unités tiennent donc en 75 Mio environ) :
/// un client qui varie les intervalles ne peut pas le faire grossir sans limite. Les clés incluent la
/// version des données ; une ingestion rend donc caduques les entrées précédentes sans invalidation
/// explicite. Un seul calcul par clé à la fois (<see cref="GetOrCreateAsync{T}"/>).
/// </summary>
internal sealed class ReadCache : IDisposable
{
    public const int Capacity = 400;

    public const int BlocksPerUnit = 100;

    private static readonly TimeSpan SlidingExpiration = TimeSpan.FromMinutes(30);

    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = Capacity, CompactionPercentage = 0.25 });
    private readonly ConcurrentDictionary<object, Lazy<Task<object>>> _inFlight = new();

    /// <summary>Entrées présentes (diagnostic et tests).</summary>
    public int Count => _cache.Count;

    public bool TryGet<T>(object key, out T value)
        where T : class
    {
        if (_cache.TryGetValue(key, out var cached) && cached is T typed)
        {
            value = typed;
            return true;
        }

        value = null!;
        return false;
    }

    /// <param name="size">Unités occupées, au moins 1 (voir <see cref="BlocksPerUnit"/>).</param>
    public void Set<T>(object key, T value, int size)
        where T : class =>
        _cache.Set(key, value, new MemoryCacheEntryOptions { Size = Math.Max(1, size), SlidingExpiration = SlidingExpiration });

    /// <summary>
    /// Valeur en cache, sinon calculée une seule fois pour toutes les requêtes concurrentes de la même clé.
    /// <paramref name="factory"/> ne doit dépendre d'aucune requête (ni portée, ni jeton d'annulation) :
    /// l'abandon du premier demandeur n'interrompt pas le calcul qu'attendent les autres. Un échec n'est pas
    /// mis en cache.
    /// </summary>
    /// <param name="cancellationToken">Abandonne l'attente de cette requête seulement.</param>
    public async Task<T> GetOrCreateAsync<T>(object key, Func<Task<T>> factory, Func<T, int> sizeOf, CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(sizeOf);
        if (TryGet(key, out T cached))
        {
            return cached;
        }

        var flight = _inFlight.GetOrAdd(key, _ => new Lazy<Task<object>>(() => CreateAsync(key, factory, sizeOf)));
        return (T)await flight.Value.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Remove(object key) => _cache.Remove(key);

    public void Clear() => _cache.Clear();

    public void Dispose() => _cache.Dispose();

    private async Task<object> CreateAsync<T>(object key, Func<Task<T>> factory, Func<T, int> sizeOf)
        where T : class
    {
        try
        {
            var value = await factory().ConfigureAwait(false);
            Set(key, value, sizeOf(value));
            return value;
        }
        finally
        {
            _inFlight.TryRemove(key, out _);
        }
    }
}
