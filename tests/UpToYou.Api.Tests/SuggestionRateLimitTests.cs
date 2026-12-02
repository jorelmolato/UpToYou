using System.Net;
using Microsoft.Extensions.Caching.Memory;
using UpToYou.Api;

namespace UpToYou.Api.Tests;

public class SuggestionRateLimitTests
{
    [Fact]
    public void AllowsThirtyPerRollingHourPerIp()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var clock = new TestTimeProvider();
        var limiter = new SuggestionRateLimiter(cache, clock);
        var first = IPAddress.Parse("192.0.2.1");
        var second = IPAddress.Parse("192.0.2.2");

        for (var i = 0; i < 30; i++)
            Assert.Null(limiter.TryAcquire(first));

        Assert.Equal(TimeSpan.FromHours(1), limiter.TryAcquire(first.MapToIPv6()));
        Assert.Null(limiter.TryAcquire(second));
        clock.Advance(TimeSpan.FromHours(1) - TimeSpan.FromTicks(1));
        Assert.Equal(TimeSpan.FromTicks(1), limiter.TryAcquire(first));
        clock.Advance(TimeSpan.FromTicks(1));
        Assert.Null(limiter.TryAcquire(first));
    }

    [Fact]
    public void ConcurrentRequestsCannotExceedTheLimit()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var limiter = new SuggestionRateLimiter(cache, new TestTimeProvider());
        var address = IPAddress.Parse("192.0.2.1");

        var results = new TimeSpan?[50];
        Parallel.For(0, results.Length, i => results[i] = limiter.TryAcquire(address));

        Assert.Equal(30, results.Count(result => result is null));
        Assert.Equal(20, results.Count(result => result is not null));
    }

    private sealed class TestTimeProvider : TimeProvider
    {
        private long timestamp;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => timestamp;
        public void Advance(TimeSpan duration) => timestamp += duration.Ticks;
    }
}
