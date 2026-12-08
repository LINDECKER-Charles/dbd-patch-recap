using DbdPatchRecap.Api.Options;
using Microsoft.Extensions.Options;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>
/// Seul lecteur de <c>Media:Enabled</c> (ADR 0007) : une image vaut <c>/media/&lt;chemin relatif&gt;</c>
/// quand les visuels sont activés, <c>null</c> partout sinon. Les dimensions ne sont pas connues du référentiel.
/// </summary>
internal sealed class ImageRefFactory(IOptions<MediaOptions> options)
{
    public bool Enabled { get; } = options.Value.Enabled;

    public ImageRefDto? Create(string? relativePath)
    {
        if (!Enabled || string.IsNullOrWhiteSpace(relativePath))
        {
            return null;
        }

        var segments = relativePath.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(segment => segment is "." or ".."))
        {
            return null;
        }

        return new ImageRefDto(MediaOptions.UrlPrefix + string.Join('/', segments.Select(Uri.EscapeDataString)), null, null);
    }
}
