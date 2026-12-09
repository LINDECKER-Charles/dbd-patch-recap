using System.Net;
using DbdPatchRecap.Api.Hosting;

namespace DbdPatchRecap.Api.Tests.Unit;

public sealed class HostingRulesTests
{
    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:1:2:3:4:5:6", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:2:ffff::1", "2001:db8:1:2::/64")]
    public void Clients_are_limited_per_address_and_per_ipv6_prefix(string address, string expected) =>
        Assert.Equal(expected, RateLimitingSetup.PartitionKeyOf(IPAddress.Parse(address)));

    [Theory]
    [InlineData(null, new string[0])]
    [InlineData("", new string[0])]
    [InlineData(" https://a.example , https://b.example,", new[] { "https://a.example", "https://b.example" })]
    public void Allowed_origins_are_a_comma_separated_list(string? configured, string[] expected) =>
        Assert.Equal(expected, CorsSetup.ParseOrigins(configured));
}
