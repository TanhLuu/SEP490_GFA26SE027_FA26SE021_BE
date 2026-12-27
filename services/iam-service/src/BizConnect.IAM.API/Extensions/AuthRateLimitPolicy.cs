using System.Threading.RateLimiting;
using BizConnect.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace BizConnect.IAM.API.Extensions;

// Every limit is per caller address. An office or a school shares one address, so sign-in and session renewal leave
// room for many people; guessing one account's password is stopped by the account lock, not by these numbers.
public sealed class AuthRateLimitOptions
{
    public int PermitLimit { get; set; } = 20;
    public int WindowSeconds { get; set; } = 60;
}
public sealed class AuthenticationRateOptions
{
    public int LoginPermitLimit { get; set; } = 60;
    public int RefreshPermitLimit { get; set; } = 300;
    public int WindowSeconds { get; set; } = 60;
}
public sealed class MfaRateLimitOptions
{
    public int PermitLimit { get; set; } = 10;
    public int WindowSeconds { get; set; } = 60;
}

public abstract class CallerRatePolicy(int permitLimit, int windowSeconds) : IRateLimiterPolicy<string>
{
    public static string Caller(HttpContext context) =>
        context.Connection.RemoteIpAddress is { } address ? ClientAddress.Key(address) : "unknown";

    public RateLimitPartition<string> GetPartition(HttpContext context) =>
        CallerRateLimit.Partition(Caller(context), permitLimit, windowSeconds);
    public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected => CallerRateLimit.RejectAsync;
}
public sealed class LoginRatePolicy(IOptions<AuthenticationRateOptions> options)
    : CallerRatePolicy(options.Value.LoginPermitLimit, options.Value.WindowSeconds);
public sealed class RefreshRatePolicy(IOptions<AuthenticationRateOptions> options)
    : CallerRatePolicy(options.Value.RefreshPermitLimit, options.Value.WindowSeconds);
// The budget belongs to the address, so asking for a fresh challenge does not renew it.
public sealed class MfaRateLimitPolicy(IOptions<MfaRateLimitOptions> options)
    : CallerRatePolicy(options.Value.PermitLimit, options.Value.WindowSeconds);
public sealed class AuthRateLimitPolicy(IOptions<AuthRateLimitOptions> options)
    : CallerRatePolicy(options.Value.PermitLimit, options.Value.WindowSeconds);
