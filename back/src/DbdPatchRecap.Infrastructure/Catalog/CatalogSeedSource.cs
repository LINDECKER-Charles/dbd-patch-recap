using System.Text.Json;

namespace DbdPatchRecap.Infrastructure.Catalog;

/// <summary>Référentiel embarqué dans l'assemblage depuis <c>tools/catalog/catalog.seed.json</c>.</summary>
internal static class CatalogSeedSource
{
    public const int SupportedFormat = 1;

    private const string ResourceName = "DbdPatchRecap.Infrastructure.Catalog.catalog.seed.json";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static async Task<CatalogSeedDocument> LoadAsync(CancellationToken cancellationToken)
    {
        await using var stream = typeof(CatalogSeedSource).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Ressource {ResourceName} absente de l'assemblage.");
        var document = await JsonSerializer.DeserializeAsync<CatalogSeedDocument>(stream, Options, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException("Référentiel vide.");
        return document.Format == SupportedFormat
            ? document
            : throw new InvalidDataException($"Format de référentiel {document.Format} non pris en charge (attendu : {SupportedFormat}).");
    }
}
