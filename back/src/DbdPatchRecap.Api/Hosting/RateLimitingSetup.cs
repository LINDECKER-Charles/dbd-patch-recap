using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using DbdPatchRecap.Api.Common;
using DbdPatchRecap.Api.Options;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace DbdPatchRecap.Api.Hosting;

/// <summary>
/// Fenêtre fixe par adresse cliente. nginx et l'edge ne voient que des adresses internes : la
/// limitation se fait ici, après <see cref="ForwardedHeadersSetup"/>. L'adresse cliente vient de
/// X-Forwarded-For, ou de CF-Connecting-IP sous le calque <c>compose.cloudflare.yaml</c>
/// (<see cref="ForwardedHeadersSetup.CloudflareClientIpKey"/>). Le refus 429 est un problème du
/// contrat (code <c>rate-limited</c>) ; type, titre et statut sont posés par <see cref="ProblemDetailsSetup"/>.
/// </summary>
internal static class RateLimitingSetup
{
    public const string PolicyName = "per-client";

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.AddPolicy(PolicyName, context =>
            {
                var limits = context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(PartitionKeyOf(context.Connection.RemoteIpAddress), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.PermitLimit,
                    Window = TimeSpan.FromSeconds(limits.WindowSeconds),
                    QueueLimit = 0,
                });
            });
            options.OnRejected = RejectAsync;
        });
        return services;
    }

    /// <summary>Une adresse IPv6 est ramenée à son /64 : un client en détient tout le préfixe.</summary>
    internal static string PartitionKeyOf(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return $"{new IPAddress(bytes)}/64";
    }

    private static async ValueTask RejectAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        var problemDetails = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context.HttpContext,
            ProblemDetails =
            {
                Status = StatusCodes.Status429TooManyRequests,
                Detail = "Trop de requêtes : réessayer plus tard.",
                Extensions = { [ProblemExtensions.Code] = ApiErrorCodes.RateLimited },
            },
        }).ConfigureAwait(false);
    }
}
