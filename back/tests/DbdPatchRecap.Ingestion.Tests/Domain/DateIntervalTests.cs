using DbdPatchRecap.Domain.Intervals;

namespace DbdPatchRecap.Ingestion.Tests.Domain;

public sealed class DateIntervalTests
{
    private static readonly DateInterval Interval = DateInterval.Create(new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 24));

    [Theory]
    [InlineData("2026-11-10", true)]
    [InlineData("2026-11-24", true)]
    [InlineData("2026-11-17", true)]
    [InlineData("2026-11-09", false)]
    [InlineData("2026-11-25", false)]
    public void Both_bounds_are_included(string date, bool expected) =>
        Assert.Equal(expected, Interval.Contains(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void A_single_day_interval_is_valid() =>
        Assert.True(DateInterval.Create(new DateOnly(2026, 11, 24), new DateOnly(2026, 11, 24)).Contains(new DateOnly(2026, 11, 24)));

    [Fact]
    public void A_start_after_the_end_is_rejected()
    {
        Assert.False(DateInterval.TryCreate(new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 24), out _));
        Assert.Throws<ArgumentException>(() => DateInterval.Create(new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 24)));
    }

    [Fact]
    public void A_timestamp_counts_on_its_utc_date()
    {
        // 23:30 à Los Angeles le 9 : déjà le 10 en UTC, donc dans l'intervalle.
        var lateEveningInLosAngeles = new DateTimeOffset(2026, 11, 9, 23, 30, 0, TimeSpan.FromHours(-8));
        // 00:30 à Paris le 25 : encore le 24 en UTC.
        var earlyMorningInParis = new DateTimeOffset(2026, 11, 25, 0, 30, 0, TimeSpan.FromHours(1));

        Assert.True(Interval.Contains(lateEveningInLosAngeles));
        Assert.True(Interval.Contains(earlyMorningInParis));
        Assert.Equal(new DateOnly(2026, 11, 24), UtcDate.Of(earlyMorningInParis));
    }
}
