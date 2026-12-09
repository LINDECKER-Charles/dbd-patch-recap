using System.Globalization;
using System.Net;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Model;
using Microsoft.Extensions.Options;

namespace DbdPatchRecap.Ingestion.Steam;

/// <summary>
/// Client typé de <c>ISteamNews/GetNewsForApp/v2</c> (parseur-steam.md §1.1) : contenu complet (<c>maxlength=0</c>),
/// flux des annonces seulement, pagination par <c>enddate</c>. Les erreurs transitoires (réseau, coupure pendant la lecture
/// du corps, délai dépassé, 408, 429, 5xx) sont rejouées avec un délai exponentiel qui respecte <c>Retry-After</c>, borné
/// par <see cref="IngestionOptions.MaxRetryDelay"/> : au-delà, la requête échoue et la collecte suivante reprendra.
/// </summary>
public sealed class SteamNewsClient(HttpClient http, IOptions<IngestionOptions> options, TimeProvider timeProvider) : ISteamNewsClient
{
    private const string Feed = "steam_community_announcements";

    public async Task<IReadOnlyList<RawNote>> GetAnnouncementsAsync(DateTimeOffset? before, int count, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var settings = options.Value;
        var query = string.Create(
            CultureInfo.InvariantCulture,
            $"ISteamNews/GetNewsForApp/v2/?appid={settings.SteamAppId}&count={count}&maxlength=0&feeds={Feed}&format=json");
        if (before is { } end)
        {
            query += string.Create(CultureInfo.InvariantCulture, $"&enddate={end.ToUnixTimeSeconds()}");
        }

        for (var attempt = 1; ; attempt++)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(settings.RequestTimeoutSeconds));
            TimeSpan? retryAfter = null;
            try
            {
                using var response = await http.GetAsync(query, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    await using var body = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
                    return await SteamNewsDocument.ReadAsync(body, timeout.Token).ConfigureAwait(false);
                }

                if (!IsTransient(response.StatusCode) || attempt >= settings.MaxAttempts)
                {
                    throw new HttpRequestException(
                        $"Steam a répondu {(int)response.StatusCode} ({response.ReasonPhrase}) après {attempt} tentative(s).",
                        null,
                        response.StatusCode);
                }

                retryAfter = RetryAfter(response);
                if (retryAfter > settings.MaxRetryDelay)
                {
                    // Attendre bloquerait toutes les collectes périodiques : la suivante reprendra.
                    throw new HttpRequestException(
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"Steam a répondu {(int)response.StatusCode} avec Retry-After {retryAfter}, au-delà de MaxRetryDelay ({settings.MaxRetryDelay})."),
                        null,
                        response.StatusCode);
                }
            }
            catch (Exception exception) when (attempt < settings.MaxAttempts && IsTransient(exception, cancellationToken))
            {
                // Erreur réseau ou délai d'une tentative dépassé : rejouée comme un 5xx.
            }

            await Task.Delay(RetryDelay(attempt, retryAfter, settings), timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool IsTransient(HttpStatusCode status) =>
        status is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout || (int)status >= 500;

    // IOException couvre HttpIOException : connexion coupée pendant la lecture d'un corps de plusieurs mégaoctets.
    private static bool IsTransient(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException { StatusCode: null } or IOException
        || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    /// <summary>Attente après l'échec de la tentative <paramref name="attempt"/> : <c>Retry-After</c>, sinon délai exponentiel plafonné.</summary>
    private static TimeSpan RetryDelay(int attempt, TimeSpan? retryAfter, IngestionOptions settings)
    {
        if (retryAfter is { } requested)
        {
            return requested;
        }

        var backoff = settings.RetryBaseDelay * Math.Pow(2, attempt - 1);
        return backoff < settings.MaxRetryDelay ? backoff : settings.MaxRetryDelay;
    }

    private TimeSpan? RetryAfter(HttpResponseMessage response) =>
        response.Headers.RetryAfter switch
        {
            { Delta: { } delta } => delta,
            { Date: { } date } => date - timeProvider.GetUtcNow() is var wait && wait > TimeSpan.Zero ? wait : TimeSpan.Zero,
            _ => null,
        };
}
