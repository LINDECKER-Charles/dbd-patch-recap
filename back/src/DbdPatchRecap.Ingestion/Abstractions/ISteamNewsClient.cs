using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Abstractions;

/// <summary>Lecture des annonces Steam (<c>ISteamNews/GetNewsForApp/v2</c>, flux <c>steam_community_announcements</c>).</summary>
public interface ISteamNewsClient
{
    /// <summary>Annonces publiées avant <paramref name="before"/> (les plus récentes si <c>null</c>), de la plus récente à la plus ancienne.</summary>
    Task<IReadOnlyList<RawNote>> GetAnnouncementsAsync(DateTimeOffset? before, int count, CancellationToken cancellationToken);
}
