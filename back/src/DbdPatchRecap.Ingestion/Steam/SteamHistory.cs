using System.Globalization;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Steam;

/// <summary>Reprise de tout l'historique des annonces, page par page en remontant le temps (<c>enddate</c>).</summary>
public static class SteamHistory
{
    /// <summary>
    /// Pages successives jusqu'à une page sans annonce nouvelle. La borne de la page suivante est la plus ancienne date
    /// vue, incluse par Steam : plusieurs annonces d'une même seconde ne sont pas perdues, les doublons sont écartés
    /// par identifiant. L'historique doit remonter jusqu'à <paramref name="floor"/> (date UTC de la plus ancienne annonce
    /// du flux) : une page vide ou tronquée en cours de route ne doit pas passer pour la fin de l'historique.
    /// </summary>
    public static async Task<IReadOnlyList<RawNote>> FetchAllAsync(ISteamNewsClient client, int pageSize, int maxPages, DateOnly floor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        var collected = new Dictionary<string, RawNote>(StringComparer.Ordinal);
        DateTimeOffset? before = null;
        for (var page = 0; page < maxPages; page++)
        {
            var notes = await client.GetAnnouncementsAsync(before, pageSize, cancellationToken).ConfigureAwait(false);
            var added = notes.Count(note => collected.TryAdd(note.ExternalId, note));
            if (added == 0)
            {
                return Complete(collected.Values, floor);
            }

            before = notes.Min(note => note.PublishedAt);
        }

        throw new InvalidOperationException($"Reprise d'historique interrompue après {maxPages} pages : la pagination Steam ne converge pas.");
    }

    /// <summary>Vrai quand une archive dont la plus ancienne publication est <paramref name="oldest"/> couvre tout l'historique.</summary>
    public static bool Reaches(DateTimeOffset? oldest, DateOnly floor) =>
        oldest is { } date && DateOnly.FromDateTime(date.UtcDateTime) <= floor;

    private static List<RawNote> Complete(IEnumerable<RawNote> collected, DateOnly floor)
    {
        List<RawNote> notes = [.. collected];
        var oldest = notes.Count == 0 ? (DateTimeOffset?)null : notes.Min(note => note.PublishedAt);
        return Reaches(oldest, floor)
            ? notes
            : throw new InvalidDataException(oldest is { } date
                ? string.Create(CultureInfo.InvariantCulture, $"Reprise d'historique incomplète : la plus ancienne annonce reçue date du {date.UtcDateTime:yyyy-MM-dd}, le flux remonte au {floor:yyyy-MM-dd} (Ingestion:HistoryFloor).")
                : "Reprise d'historique vide : Steam n'a renvoyé aucune annonce.");
    }
}
