using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.Caching;

public sealed record RedisRateRule(string Policy, string Caller, int PermitLimit, int WindowSeconds);
public delegate RedisRateRule? RedisRateSelector(HttpContext context);

public sealed class RedisHttpMiddleware(RequestDelegate next)
{
    private readonly LocalRateCounter local = new();

    public async Task InvokeAsync(HttpContext context, RedisRuntime redis, IEnumerable<RedisRateSelector> selectors)
    {
        if (redis.RateEnabled)
        {
            foreach (var select in selectors)
            {
                if (select(context) is not { } rule) continue;
                if (rule.PermitLimit is < 1 or > 1000000 || rule.WindowSeconds is < 1 or > 3600)
                    throw new InvalidOperationException("Invalid distributed rate-limit policy.");
                var result = await redis.IncrementAsync(rule.Policy, rule.Caller, rule.WindowSeconds, context.RequestAborted);
                // Redis control unreachable: keep enforcing the same limit per instance instead of refusing all traffic.
                var (count, retry) = result.Available
                    ? (result.Count, result.RetryMilliseconds)
                    : local.Increment(rule.Policy, rule.Caller, rule.WindowSeconds);
                if (count > rule.PermitLimit)
                {
                    const string code = "RATE_LIMITED";
                    context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                    context.Response.Headers.CacheControl = "no-store";
                    context.Response.Headers.RetryAfter = Math.Ceiling(retry / 1000d).ToString(CultureInfo.InvariantCulture);
                    await context.Response.WriteAsJsonAsync(new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests, Title = code,
                        Extensions = { ["code"] = code, ["traceId"] = context.TraceIdentifier }
                    }, cancellationToken: context.RequestAborted);
                    return;
                }
            }
        }
        await next(context);
        if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method)
            && !HttpMethods.IsOptions(context.Request.Method) && context.Response.StatusCode is >= 200 and < 300)
            await redis.InvalidateAsync(CancellationToken.None);
    }
}

/// <summary>Fixed windows held in this process, used only while Redis control is unreachable. With several
/// instances each enforces the limit on its own share of the traffic.</summary>
public sealed class LocalRateCounter
{
    private const int MaxWindows = 10000;
    private readonly ConcurrentDictionary<string, Window> windows = new(StringComparer.Ordinal);

    private sealed class Window(long start, long length)
    {
        public long Start = start;
        public readonly long Length = length;
        public long Count;
    }

    public (long Count, long RetryMilliseconds) Increment(string policy, string caller, int seconds)
    {
        var now = Environment.TickCount64;
        var length = seconds * 1000L;
        if (windows.Count >= MaxWindows)
            foreach (var entry in windows)
                if (now - Interlocked.Read(ref entry.Value.Start) >= entry.Value.Length) windows.TryRemove(entry);
        var window = windows.GetOrAdd(policy + "|" + caller, _ => new Window(now, length));
        lock (window)
        {
            if (now - window.Start >= window.Length) { window.Start = now; window.Count = 0; }
            return (++window.Count, Math.Max(1, window.Start + window.Length - now));
        }
    }
}

public static class RedisHttp
{
    public static IApplicationBuilder UseBizConnectRedis(this IApplicationBuilder app)
    {
        // Validate enabled configuration before accepting requests, not on first cache hit.
        _ = app.ApplicationServices.GetRequiredService<RedisRuntime>();
        return app.UseMiddleware<RedisHttpMiddleware>();
    }
}
