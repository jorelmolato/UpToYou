using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Caching.Memory;

namespace UpToYou.Api;

public sealed class SuggestionRateLimiter(IMemoryCache cache, TimeProvider timeProvider)
{
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);
    private readonly object sync = new();

    public TimeSpan? TryAcquire(IPAddress? address)
    {
        var key = $"suggestion:{(address is null ? "unknown" : address.MapToIPv6().ToString())}";
        lock (sync)
        {
            var now = timeProvider.GetTimestamp();
            if (!cache.TryGetValue(key, out Queue<long>? requests) || requests is null)
                requests = new Queue<long>();

            while (requests.Count > 0 && timeProvider.GetElapsedTime(requests.Peek(), now) >= Window)
                requests.Dequeue();

            if (requests.Count >= 30)
                return Window - timeProvider.GetElapsedTime(requests.Peek(), now);

            requests.Enqueue(now);
            cache.Set(key, requests, Window);
            return null;
        }
    }
}

public sealed class SuggestionRateLimitFilter(SuggestionRateLimiter limiter, ILogger<SuggestionRateLimitFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var address = context.HttpContext.Connection.RemoteIpAddress;
        if (address is null)
            logger.LogWarning("Client IP address unavailable; applying the shared unknown-client suggestion limit.");

        var retryAfter = limiter.TryAcquire(address);
        if (retryAfter is not null)
        {
            context.HttpContext.Response.Headers.RetryAfter =
                Math.Ceiling(retryAfter.Value.TotalSeconds).ToString(CultureInfo.InvariantCulture);
            context.Result = new ObjectResult(new { error = "Suggestion limit reached. Please try again later." })
            {
                StatusCode = StatusCodes.Status429TooManyRequests
            };
            return;
        }

        await next();
    }
}
