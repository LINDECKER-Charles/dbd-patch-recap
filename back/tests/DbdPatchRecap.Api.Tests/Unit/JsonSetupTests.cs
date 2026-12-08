using System.Text.Json;
using DbdPatchRecap.Api.Hosting.Json;
using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Api.Tests.Unit;

public sealed class JsonSetupTests
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        JsonSetup.Apply(options);
        return options;
    }

    private sealed record Sample(PatchType Type, Category? Topic, Nature[] Natures, DateTimeOffset PublishedAt, DateOnly Date, string? Name);

    [Fact]
    public void The_contract_shape_is_produced()
    {
        var sample = new Sample(
            PatchType.MidChapter,
            null,
            [Nature.Unclassified, Nature.Fix],
            new DateTimeOffset(2026, 12, 1, 19, 3, 30, 250, TimeSpan.FromHours(1)),
            new DateOnly(2026, 12, 1),
            null);

        var json = JsonSerializer.Serialize(sample, Options);

        Assert.Equal(
            """{"type":"mid-chapter","topic":null,"natures":["unclassified","fix"],"publishedAt":"2026-12-01T18:03:30Z","date":"2026-12-01","name":null}""",
            json);
    }

    [Fact]
    public void Enumerations_read_back_from_their_kebab_case_text()
    {
        var sample = JsonSerializer.Deserialize<Sample>(
            """{"type":"ptb","topic":"new-content","natures":["rework"],"publishedAt":"2026-12-01T18:03:30Z","date":"2026-12-01","name":"x"}""",
            Options)!;

        Assert.Equal((PatchType.Ptb, Category.NewContent, Nature.Rework), (sample.Type, sample.Topic, Assert.Single(sample.Natures)));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Sample>("""{"type":"MidChapter"}""", Options));
    }
}
