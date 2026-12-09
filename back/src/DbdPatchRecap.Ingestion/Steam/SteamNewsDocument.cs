using System.Text.Json;
using System.Text.Json.Serialization;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Steam;

/// <summary>Réponse de <c>ISteamNews/GetNewsForApp/v2</c>, lue telle quelle (collecte et <c>import-file</c>).</summary>
public static class SteamNewsDocument
{
    /// <summary>Seul flux suivi : les annonces officielles de la page Steam du jeu.</summary>
    public const string AnnouncementsFeed = "steam_community_announcements";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Annonces du flux suivi, dans l'ordre de la réponse. Les items d'autres flux sont écartés.</summary>
    public static async Task<IReadOnlyList<RawNote>> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var envelope = await JsonSerializer.DeserializeAsync<Envelope>(stream, Options, cancellationToken).ConfigureAwait(false);
        var items = envelope?.AppNews?.NewsItems
            ?? throw new InvalidDataException("Réponse Steam sans « appnews.newsitems ».");
        return [.. items.Where(IsAnnouncement).Select(ToRawNote)];
    }

    /// <summary>Un item isolé (objet <c>newsitem</c>), tel que conservé dans les fixtures.</summary>
    public static RawNote ReadItem(string json)
    {
        var item = JsonSerializer.Deserialize<NewsItem>(json, Options) ?? throw new InvalidDataException("Item Steam vide.");
        return ToRawNote(item);
    }

    private static bool IsAnnouncement(NewsItem item) =>
        item.FeedName is null || string.Equals(item.FeedName, AnnouncementsFeed, StringComparison.Ordinal);

    private static RawNote ToRawNote(NewsItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Gid) || item.Title is null)
        {
            throw new InvalidDataException("Item Steam sans identifiant ou sans titre.");
        }

        return new RawNote(
            SourceKind.Steam,
            item.Gid,
            item.Title,
            string.IsNullOrWhiteSpace(item.Url) ? null : item.Url,
            DateTimeOffset.FromUnixTimeSeconds(item.Date),
            item.Contents ?? string.Empty,
            item.Tags ?? []);
    }

    private sealed record Envelope([property: JsonPropertyName("appnews")] AppNews? AppNews);

    private sealed record AppNews([property: JsonPropertyName("newsitems")] IReadOnlyList<NewsItem>? NewsItems);

    private sealed record NewsItem(
        string? Gid,
        string? Title,
        string? Url,
        string? Contents,
        long Date,
        [property: JsonPropertyName("feedname")] string? FeedName,
        IReadOnlyList<string>? Tags);
}
