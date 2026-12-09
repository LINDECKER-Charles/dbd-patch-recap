using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Api.Options;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace DbdPatchRecap.Api.Common.Caching;

/// <summary>
/// Revalidation HTTP des lectures : <c>ETag</c> faible <c>W/"{version des données}-{empreinte}"</c> (la
/// compression change les octets d'une même représentation, RFC 9110 §8.8.1),
/// <c>Cache-Control: public, no-cache</c>, <c>304</c> sur un <c>If-None-Match</c> qui correspond.
/// L'empreinte couvre ce qui change la réponse sans changer les données : build déployé (version
/// complète et <c>Observability:Version</c>, l'étiquette d'image), visuels activés et, selon le point d'accès, un discriminant (date du jour pour une fin d'intervalle par
/// défaut, dernière exécution pour <c>/api/meta</c>). Le gestionnaire s'exécute d'abord : seule une
/// réponse 200 est étiquetée, une erreur ou une redirection ne devient jamais un 304.
/// </summary>
internal sealed class ConditionalReadFilter(Func<HttpContext, CancellationToken, ValueTask<string?>>? discriminator) : IEndpointFilter
{
    public const string CacheControl = "public, no-cache";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var http = context.HttpContext;
        var cancellationToken = http.RequestAborted;

        // Lue avant le gestionnaire : l'étiquette ne peut pas annoncer des données plus récentes que celles servies.
        var dataVersion = await http.RequestServices.GetRequiredService<DataVersionAccessor>().GetAsync(cancellationToken).ConfigureAwait(false);
        var result = await next(context).ConfigureAwait(false);
        if (result is not IStatusCodeHttpResult { StatusCode: StatusCodes.Status200OK })
        {
            return result;
        }

        var variant = discriminator is null ? null : await discriminator(http, cancellationToken).ConfigureAwait(false);
        var mediaEnabled = http.RequestServices.GetRequiredService<ImageRefFactory>().Enabled;
        var deployed = http.RequestServices.GetRequiredService<IOptions<ObservabilityOptions>>().Value.Version;
        var tag = new EntityTagHeaderValue(CreateTag(dataVersion, $"{ApiInfo.Build}|{deployed}", mediaEnabled, variant), isWeak: true);
        http.Response.Headers.ETag = tag.ToString();
        http.Response.Headers.CacheControl = CacheControl;

        return Matches(http.Request, tag) ? Results.StatusCode(StatusCodes.Status304NotModified) : result;
    }

    internal static string CreateTag(long dataVersion, string build, bool mediaEnabled, string? variant)
    {
        var fingerprint = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{build}|{(mediaEnabled ? 1 : 0)}|{variant}")))[..12];
        return string.Create(CultureInfo.InvariantCulture, $"\"{dataVersion}-{fingerprint}\"");
    }

    private static bool Matches(HttpRequest request, EntityTagHeaderValue tag)
    {
        var header = request.Headers.IfNoneMatch;
        if (header.Count == 0 || !EntityTagHeaderValue.TryParseList(header, out var candidates))
        {
            return false;
        }

        // If-None-Match se compare faiblement (RFC 9110 §13.1.2).
        return candidates.Any(candidate => candidate.Equals(EntityTagHeaderValue.Any) || candidate.Compare(tag, useStrongComparison: false));
    }
}

internal static class ConditionalReadExtensions
{
    public static RouteHandlerBuilder WithConditionalRead(
        this RouteHandlerBuilder builder,
        Func<HttpContext, CancellationToken, ValueTask<string?>>? discriminator = null) =>
        builder.AddEndpointFilter(new ConditionalReadFilter(discriminator));
}
