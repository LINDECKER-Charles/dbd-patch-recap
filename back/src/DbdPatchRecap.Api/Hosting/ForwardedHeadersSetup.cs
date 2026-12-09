using Microsoft.AspNetCore.HttpOverrides;

namespace DbdPatchRecap.Api.Hosting;

/// <summary>Adresse et schéma du client relayés par l'edge puis nginx, acceptés des seuls réseaux privés Docker.</summary>
internal static class ForwardedHeadersSetup
{
    /// <summary>
    /// Vrai seulement sous le calque <c>compose.cloudflare.yaml</c> : derrière le proxy de Cloudflare,
    /// l'edge pose dans X-Forwarded-For l'adresse du nœud, partagée par tous les visiteurs d'un POP.
    /// </summary>
    public const string CloudflareClientIpKey = "ForwardedHeaders:CloudflareClientIp";

    private const string CloudflareClientIpHeader = "CF-Connecting-IP";

    private static readonly string[] TrustedNetworks = ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "127.0.0.0/8", "::1/128"];

    public static IServiceCollection AddApiForwardedHeaders(this IServiceCollection services)
    {
        services.AddOptions<ForwardedHeadersOptions>().Configure<IConfiguration>((options, configuration) =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var network in TrustedNetworks)
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }

            if (configuration.GetValue<bool>(CloudflareClientIpKey))
            {
                // Sûr uniquement parce que la garde `origine-cloudflare` de l'edge coupe tout pair qui
                // n'est ni Cloudflare ni privé : Cloudflare écrase l'en-tête qu'un visiteur enverrait.
                // X-Forwarded-For n'est alors plus lu : sans l'en-tête, le client reste nginx.
                options.ForwardedForHeaderName = CloudflareClientIpHeader;
                options.ForwardLimit = 1;
            }
            else
            {
                options.ForwardLimit = 2;
            }
        });
        return services;
    }
}
