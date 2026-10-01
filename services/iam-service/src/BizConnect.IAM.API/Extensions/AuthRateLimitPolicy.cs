using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace BizConnect.IAM.API.Extensions;

public sealed class AuthRateLimitOptions
{
    public int PermitLimit { get; set; } = 20;
    public int WindowSeconds { get; set; } = 60;
}

public sealed class AuthenticationRateOptions
{
    public int LoginPermitLimit { get; set; } = 10;
    public int RefreshPermitLimit { get; set; } = 30;
    public int WindowSeconds { get; set; } = 60;
}
public abstract class AuthenticationRatePolicy(IOptions<AuthenticationRateOptions> options, bool login) : IRateLimiterPolicy<string>
{
    public RateLimitPartition<string> GetPartition(HttpContext context) => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = login ? options.Value.LoginPermitLimit : options.Value.RefreshPermitLimit,
            Window = TimeSpan.FromSeconds(options.Value.WindowSeconds), QueueLimit = 0, AutoReplenishment = true
        });
    public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected => async (context, _) =>
        await Results.Problem(statusCode: 429, title: "Too many requests.", extensions: new Dictionary<string, object?>
        { ["code"] = "RATE_LIMITED", ["traceId"] = context.HttpContext.TraceIdentifier }).ExecuteAsync(context.HttpContext);
}
public sealed class LoginRatePolicy(IOptions<AuthenticationRateOptions> options) : AuthenticationRatePolicy(options, true);
public sealed class RefreshRatePolicy(IOptions<AuthenticationRateOptions> options) : AuthenticationRatePolicy(options, false);

public sealed class MfaRateLimitOptions
{
    public int PermitLimit { get; set; } = 5;
    public int WindowSeconds { get; set; } = 60;
}
public sealed class MfaRateLimitPolicy(IOptions<MfaRateLimitOptions> options) : IRateLimiterPolicy<string>
{
    // Shared IP budget cannot be bypassed by asking for a fresh challenge.
    public RateLimitPartition<string> GetPartition(HttpContext context) => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        { PermitLimit = options.Value.PermitLimit, Window = TimeSpan.FromSeconds(options.Value.WindowSeconds), QueueLimit = 0, AutoReplenishment = true });
    public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected => async (context, _) =>
        await Results.Problem(statusCode: 429, title: "Too many requests.", extensions: new Dictionary<string, object?>
        { ["code"] = "RATE_LIMITED", ["traceId"] = context.HttpContext.TraceIdentifier }).ExecuteAsync(context.HttpContext);
}

public sealed class AuthRateLimitPolicy(IOptions<AuthRateLimitOptions> options) : IRateLimiterPolicy<string>
{
    public RateLimitPartition<string> GetPartition(HttpContext context)
        => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = options.Value.PermitLimit,
                Window = TimeSpan.FromSeconds(options.Value.WindowSeconds),
                QueueLimit = 0, AutoReplenishment = true
            });

    public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected => async (context, _) =>
        await Results.Problem(statusCode: 429, title: "Too many requests.",
            extensions: new Dictionary<string, object?>
            {
                ["code"] = "RATE_LIMITED", ["traceId"] = context.HttpContext.TraceIdentifier
            }).ExecuteAsync(context.HttpContext);
}
