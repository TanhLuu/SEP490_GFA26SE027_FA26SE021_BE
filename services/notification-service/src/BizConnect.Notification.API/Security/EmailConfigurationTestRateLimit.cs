using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.Notification.API.Security;

public sealed class EmailConfigurationTestRateLimit : IRateLimiterPolicy<string>
{
    public const string Policy = "notification-smtp-test";
    public const int PermitLimit = 10;
    public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected => async (context, ct) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
            context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retry.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await context.HttpContext.Response.WriteAsJsonAsync(new
        { status = 429, title = "RATE_LIMITED", code = "RATE_LIMITED" }, cancellationToken: ct);
    };
    // Runs after authorization. Account identity comes from IAM, never a caller-selected header.
    // Per-process abuse protection; durable delivery correctness remains a PostgreSQL concern.
    public RateLimitPartition<string> GetPartition(HttpContext context) => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unauthenticated",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = PermitLimit, Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0, AutoReplenishment = true });
}
