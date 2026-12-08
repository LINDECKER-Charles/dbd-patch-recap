using DbdPatchRecap.Api.Common.Caching;

namespace DbdPatchRecap.Api.Tests.Unit;

public sealed class ReadCacheTests
{
    [Fact]
    public async Task Concurrent_requests_for_a_cold_key_compute_once()
    {
        using var cache = new ReadCache();
        var release = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;

        var waiting = Enumerable.Range(0, 8)
            .Select(_ => cache.GetOrCreateAsync("key", () => { Interlocked.Increment(ref calls); return release.Task; }, _ => 1, CancellationToken.None))
            .ToList();
        release.SetResult("value");
        var values = await Task.WhenAll(waiting);

        Assert.Equal(1, calls);
        Assert.All(values, value => Assert.Equal("value", value));
        Assert.True(cache.TryGet("key", out string cached));
        Assert.Equal("value", cached);
    }

    [Fact]
    public async Task An_abandoned_wait_does_not_cancel_the_computation_others_wait_for()
    {
        using var cache = new ReadCache();
        var release = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var abandoned = new CancellationTokenSource();

        var first = cache.GetOrCreateAsync("key", () => release.Task, _ => 1, abandoned.Token);
        var second = cache.GetOrCreateAsync("key", () => Task.FromResult("other"), _ => 1, CancellationToken.None);
        await abandoned.CancelAsync();
        release.SetResult("value");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        Assert.Equal("value", await second);
    }

    [Fact]
    public async Task A_failure_is_not_cached()
    {
        using var cache = new ReadCache();

        await Assert.ThrowsAsync<InvalidOperationException>(() => cache.GetOrCreateAsync<string>("key", () => throw new InvalidOperationException(), _ => 1, CancellationToken.None));
        var retried = await cache.GetOrCreateAsync("key", () => Task.FromResult("value"), _ => 1, CancellationToken.None);

        Assert.Equal("value", retried);
    }
}
