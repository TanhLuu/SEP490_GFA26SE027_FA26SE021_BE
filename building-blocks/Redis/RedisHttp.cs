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
                if (!result.Available || result.Count > rule.PermitLimit)
                {
                    var status = result.Available ? 429 : 503;
                    var code = result.Available ? "RATE_LIMITED" : "RATE_LIMIT_UNAVAILABLE";
                    context.Response.StatusCode = status;
                    context.Response.Headers.CacheControl = "no-store";
                    context.Response.Headers.RetryAfter = Math.Ceiling((result.Available ? result.RetryMilliseconds : 1000) / 1000d).ToString(CultureInfo.InvariantCulture);
                    await context.Response.WriteAsJsonAsync(new ProblemDetails
                    {
                        Status = status, Title = code,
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

public static class RedisHttp
{
    public static IApplicationBuilder UseBizConnectRedis(this IApplicationBuilder app)
    {
        // Validate enabled configuration before accepting requests, not on first cache hit.
        _ = app.ApplicationServices.GetRequiredService<RedisRuntime>();
        return app.UseMiddleware<RedisHttpMiddleware>();
    }
}
