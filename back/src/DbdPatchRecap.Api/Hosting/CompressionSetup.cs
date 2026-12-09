using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;

namespace DbdPatchRecap.Api.Hosting;

/// <summary>
/// Brotli puis Gzip. Activée sous HTTPS : TLS est terminé par l'edge et les réponses, publiques,
/// ne portent aucun secret (pas d'exposition de type BREACH). Niveau <c>Optimal</c> : au niveau
/// <c>Fastest</c>, Brotli produisait un récap de deux ans deux fois plus lourd que Gzip.
/// </summary>
internal static class CompressionSetup
{
    public static IServiceCollection AddApiCompression(this IServiceCollection services)
    {
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Append("application/problem+json");
        });
        services.Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);
        services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);
        return services;
    }
}
