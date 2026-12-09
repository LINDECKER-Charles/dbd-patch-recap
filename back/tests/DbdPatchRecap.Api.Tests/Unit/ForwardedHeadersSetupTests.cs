using System.Net;
using DbdPatchRecap.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DbdPatchRecap.Api.Tests.Unit;

/// <summary>
/// Chaîne vue par l'API en production : client → (Cloudflare) → edge → nginx → API. L'edge réécrit
/// X-Forwarded-For avec son pair TCP, nginx y ajoute l'adresse de l'edge et se présente lui-même.
/// </summary>
public sealed class ForwardedHeadersSetupTests
{
    private const string Nginx = "172.18.0.5";
    private const string EdgePeer = "198.51.100.77";
    private const string ForwardedFor = EdgePeer + ", 172.18.0.9";
    private const string Visitor = "203.0.113.5";

    [Fact]
    public async Task Without_cloudflare_the_client_is_the_peer_of_the_edge()
    {
        var context = await ForwardAsync(cloudflare: null, cfConnectingIp: Visitor);

        Assert.Equal(IPAddress.Parse(EdgePeer), context.Connection.RemoteIpAddress);
        Assert.Equal("https", context.Request.Scheme);
    }

    [Fact]
    public async Task Behind_cloudflare_the_client_is_cf_connecting_ip_not_the_cloudflare_node()
    {
        var context = await ForwardAsync(cloudflare: "true", cfConnectingIp: Visitor);

        Assert.Equal(IPAddress.Parse(Visitor), context.Connection.RemoteIpAddress);
        Assert.Equal("https", context.Request.Scheme);
    }

    [Fact]
    public async Task Behind_cloudflare_a_request_without_cf_connecting_ip_never_trusts_x_forwarded_for()
    {
        var context = await ForwardAsync(cloudflare: "true", cfConnectingIp: null);

        Assert.Equal(IPAddress.Parse(Nginx), context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task Cf_connecting_ip_is_ignored_from_an_untrusted_peer()
    {
        var context = await ForwardAsync(cloudflare: "true", cfConnectingIp: Visitor, peer: "192.0.2.10");

        Assert.Equal(IPAddress.Parse("192.0.2.10"), context.Connection.RemoteIpAddress);
    }

    private static async Task<HttpContext> ForwardAsync(string? cloudflare, string? cfConnectingIp, string peer = Nginx)
    {
        var settings = new Dictionary<string, string?>();
        if (cloudflare is not null)
        {
            settings["ForwardedHeaders:CloudflareClientIp"] = cloudflare;
        }

        var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        services.AddApiForwardedHeaders();
        await using var provider = services.BuildServiceProvider();

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(peer);
        context.Request.Scheme = "http";
        context.Request.Headers["X-Forwarded-For"] = ForwardedFor;
        context.Request.Headers["X-Forwarded-Proto"] = "https";
        if (cfConnectingIp is not null)
        {
            context.Request.Headers["CF-Connecting-IP"] = cfConnectingIp;
        }

        var middleware = new ForwardedHeadersMiddleware(
            _ => Task.CompletedTask,
            NullLoggerFactory.Instance,
            provider.GetRequiredService<IOptions<ForwardedHeadersOptions>>());
        await middleware.Invoke(context);
        return context;
    }
}
