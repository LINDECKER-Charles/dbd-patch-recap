using DbdPatchRecap.Domain.Intervals;
using DbdPatchRecap.Domain.Versions;

namespace DbdPatchRecap.Ingestion.Tests.Domain;

public sealed class RecapIntervalRuleTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    private static readonly Dictionary<GameVersion, DateOnly> LiveDates = new()
    {
        [GameVersion.Parse("10.2.0")] = new DateOnly(2026, 9, 2),
        [GameVersion.Parse("10.3.0")] = new DateOnly(2026, 11, 24),
    };

    private static IntervalResolution Resolve(DateOnly? from = null, string? fromVersion = null, DateOnly? to = null, string? toVersion = null) =>
        RecapIntervalRule.Resolve(
            new IntervalQuery(from, fromVersion, to, toVersion),
            version => LiveDates.TryGetValue(version, out var date) ? date : null,
            Today);

    [Fact]
    public void The_end_defaults_to_today()
    {
        var resolution = Resolve(from: new DateOnly(2026, 10, 1));

        Assert.True(resolution.Succeeded);
        Assert.Equal(DateInterval.Create(new DateOnly(2026, 10, 1), Today), resolution.Interval);
        Assert.Null(resolution.ToVersion);
    }

    [Fact]
    public void A_version_becomes_the_date_of_its_live_patch_and_is_included()
    {
        var resolution = Resolve(fromVersion: "10.2.0", toVersion: "10.3.0");

        Assert.True(resolution.Succeeded);
        Assert.Equal(new DateOnly(2026, 9, 2), resolution.Interval.From);
        Assert.Equal(new DateOnly(2026, 11, 24), resolution.Interval.To);
        Assert.Equal(GameVersion.Parse("10.2.0"), resolution.FromVersion);
        Assert.Equal(GameVersion.Parse("10.3.0"), resolution.ToVersion);
    }

    [Fact]
    public void A_start_is_required()
    {
        var resolution = Resolve(to: Today);

        Assert.Equal(IntervalError.InvalidInterval, resolution.Error);
        Assert.NotNull(resolution.Detail);
    }

    [Fact]
    public void A_start_given_twice_is_rejected() =>
        Assert.Equal(IntervalError.InvalidInterval, Resolve(from: Today, fromVersion: "10.3.0").Error);

    [Fact]
    public void An_end_given_twice_is_rejected() =>
        Assert.Equal(IntervalError.InvalidInterval, Resolve(from: new DateOnly(2026, 1, 1), to: Today, toVersion: "10.3.0").Error);

    [Fact]
    public void A_start_after_the_end_is_rejected() =>
        Assert.Equal(IntervalError.InvalidInterval, Resolve(fromVersion: "10.3.0", toVersion: "10.2.0").Error);

    [Theory]
    [InlineData("10.2.1")]
    [InlineData("not-a-version")]
    public void An_unknown_or_malformed_version_is_reported(string version) =>
        Assert.Equal(IntervalError.UnknownVersion, Resolve(fromVersion: version).Error);

    [Fact]
    public void An_unknown_end_version_is_reported() =>
        Assert.Equal(IntervalError.UnknownVersion, Resolve(from: new DateOnly(2026, 1, 1), toVersion: "11.0.0").Error);
}
