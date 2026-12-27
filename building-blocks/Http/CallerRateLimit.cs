using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.Http;

/// <summary>In-process request limits per caller. Windows start on the clock (each minute, each 10 seconds), so a
/// refused caller is told the seconds that are left; the limiter itself only knows the length of a whole window.</summary>
public static class CallerRateLimit
{
    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public static RateLimitPartition<string> Partition(string caller, int permitLimit, int windowSeconds) =>
        RateLimitPartition.GetFixedWindowLimiter($"{caller}|{Now / windowSeconds}", _ => new FixedWindowRateLimiterOptions
        { PermitLimit = permitLimit, Window = TimeSpan.FromSeconds(windowSeconds), QueueLimit = 0, AutoReplenishment = true });

    public static async ValueTask RejectAsync(OnRejectedContext rejected, CancellationToken cancellationToken)
    {
        var context = rejected.HttpContext;
        context.Response.Headers.CacheControl = "no-store";
        if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var window) && window.TotalSeconds >= 1)
            context.Response.Headers.RetryAfter = ((long)window.TotalSeconds - Now % (long)window.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        await Results.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests.",
            extensions: new Dictionary<string, object?> { ["code"] = "RATE_LIMITED", ["traceId"] = context.TraceIdentifier })
            .ExecuteAsync(context);
    }
}
