using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace BizConnect.IAM.API.Extensions;

public sealed class InvitationRateLimitOptions
{
    public int PermitLimit { get; set; } = 20;
    public int WindowSeconds { get; set; } = 60;
}
public sealed class InvitationRateLimitPolicy(IOptions<InvitationRateLimitOptions> options) : IRateLimiterPolicy<string>
{
    public RateLimitPartition<string> GetPartition(HttpContext context) => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        { PermitLimit = options.Value.PermitLimit, Window = TimeSpan.FromSeconds(options.Value.WindowSeconds), QueueLimit = 0, AutoReplenishment = true });
    public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected => async (context, _) =>
        await Results.Problem(statusCode: 429, title: "Too many requests.", extensions: new Dictionary<string, object?>
        { ["code"] = "RATE_LIMITED", ["traceId"] = context.HttpContext.TraceIdentifier }).ExecuteAsync(context.HttpContext);
}
