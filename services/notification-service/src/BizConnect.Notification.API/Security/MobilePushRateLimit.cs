using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.Notification.API.Security;

public sealed class MobilePushRateLimit : IRateLimiterPolicy<string>
{
    public const int PermitLimit = 30;
    public const string Policy = "notification-mobile-device-registration";
    public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected => async (context, ct) =>
    {
        context.HttpContext.Response.StatusCode = 429;
        await context.HttpContext.Response.WriteAsJsonAsync(new {status = 429, code = "RATE_LIMITED"}, cancellationToken: ct);
    };
    public RateLimitPartition<string> GetPartition(HttpContext context) => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unauthenticated",
        _ => new FixedWindowRateLimiterOptions {PermitLimit = PermitLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true});
}
