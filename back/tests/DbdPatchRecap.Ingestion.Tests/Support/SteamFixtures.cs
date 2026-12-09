using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Steam;

namespace DbdPatchRecap.Ingestion.Tests.Support;

/// <summary>Annonces Steam réelles de <c>Fixtures/steam</c>, archivées telles quelles.</summary>
internal static class SteamFixtures
{
    public static readonly string[] All =
    [
        "1.0.2-live", "5.1.0-live", "6.7.0-live", "7.0.0-live", "7.6.0-live", "8.1.0-live", "8.6.0-live", "9.5.0-ptb", "9.5.0-live",
        "9.6.0-live", "10.0.0-live", "10.0.1-live", "10.0.3-live", "10.2.0-live", "10.2.2a-live", "10.3.0-ptb",
        "10.3.0-ptb_to_live", "10.3.0-live", "10.3.1-live",
    ];

    public static RawNote Raw(string name) =>
        SteamNewsDocument.ReadItem(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "steam", $"{name}.json")));

    public static ArchivedNote Archived(string name, long id = 1) => ToArchived(Raw(name), id);

    public static ArchivedNote ToArchived(RawNote raw, long id) =>
        new(id, raw.Source, raw.ExternalId, raw.Title, raw.Url, raw.PublishedAt, raw.PublishedAt, raw.Content, ContentHash.Sha256Hex(raw.Content), raw.Tags);
}
