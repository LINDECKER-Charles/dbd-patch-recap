using DbdPatchRecap.Api.Hosting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DbdPatchRecap.Api.Tests.Fixtures;

public sealed class RecapApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Pas Development : vérifie que l'API se compose sans OpenAPI ni Scalar.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Cors:AllowedOrigins", string.Join(',', CorsSetup.DevelopmentOrigins));
        builder.UseSetting("RateLimit:PermitLimit", "10000");
        builder.UseSetting("RateLimit:WindowSeconds", "60");
    }
}
