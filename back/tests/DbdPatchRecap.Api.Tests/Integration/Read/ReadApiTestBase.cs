using System.Net;
using System.Text.Json;
using DbdPatchRecap.Api.Tests.Fixtures;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DbdPatchRecap.Api.Tests.Integration.Read;

public abstract class ReadApiTestBase(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    internal async Task<RecapDataset> SeedAsync()
    {
        await using var database = CreateDbContext();
        return await RecapDataset.SeedAsync(database);
    }

    protected HttpClient CreateClient() =>
        Fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    protected async Task<JsonElement> GetJsonAsync(string path)
    {
        using var client = CreateClient();
        using var response = await client.GetAsync(path);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path} : {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return await ReadJsonAsync(response);
    }

    protected async Task<JsonElement> GetProblemAsync(string path, HttpStatusCode expected)
    {
        using var client = CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return await ReadJsonAsync(response);
    }

    protected static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    protected static string[] Strings(JsonElement array, string property) =>
        [.. array.EnumerateArray().Select(item => item.GetProperty(property).GetString()!)];
}
