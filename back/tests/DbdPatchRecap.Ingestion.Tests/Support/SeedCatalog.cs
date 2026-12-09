using System.Globalization;
using System.Text.Json;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Tests.Support;

/// <summary>Référentiel réel (<c>tools/catalog/catalog.seed.json</c>) au format de l'instantané chargé en base.</summary>
internal static class SeedCatalog
{
    private static readonly Lazy<CatalogSnapshot> Loaded = new(Load);

    public static CatalogSnapshot Snapshot => Loaded.Value;

    public static ElementCatalog Create() => new(Snapshot);

    private static CatalogSnapshot Load()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "catalog", "catalog.seed.json")));
        var entries = document.RootElement.GetProperty("elements").EnumerateArray().Select(element =>
        {
            var key = element.GetProperty("key").GetString()!;
            if (!ElementKey.TryParse(key, out var kind, out _))
            {
                throw new InvalidDataException($"Clé de référentiel invalide : {key}.");
            }

            return new CatalogEntry(
                key,
                kind,
                element.GetProperty("name").GetString()!,
                Text(element, "role") is { } role ? EnumText.Parse<Role>(role) : null,
                Text(element, "ownerKey"),
                ElementOrigin.Catalog,
                element.TryGetProperty("aliases", out var aliases) ? [.. aliases.EnumerateArray().Select(alias => alias.GetString()!)] : [],
                Text(element, "number"),
                Text(element, "releaseDate") is { } date ? DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null);
        });
        return new CatalogSnapshot([.. entries]);
    }

    private static string? Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
