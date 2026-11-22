using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Ocelot.Requester;

namespace BizConnect.Gateway.Security;

public sealed class GatewayTrafficPolicy
{
    public bool RateLimitingEnabled { get; private init; }
    public int? PermitLimit { get; private init; }
    public int? WindowSeconds { get; private init; }
    public int? DownstreamTimeoutSeconds { get; private init; }
    private PathString[] proxyPrefixes = [];

    public static GatewayTrafficPolicy Create(IConfiguration configuration)
    {
        var rateEnabled = configuration.GetValue<bool>("RateLimiting:Enabled");
        var permitLimit = configuration.GetValue<int?>("RateLimiting:PermitLimit");
        var windowSeconds = configuration.GetValue<int?>("RateLimiting:WindowSeconds");
        var timeoutEnabled = configuration.GetValue<bool>("DownstreamTimeout:Enabled");
        var timeoutSeconds = configuration.GetValue<int?>("DownstreamTimeout:Seconds");
        if ((rateEnabled && permitLimit is null) || permitLimit is <= 0)
            throw new InvalidOperationException("RateLimiting:PermitLimit must be positive and supplied when enabled.");
        ValidateSeconds(windowSeconds, rateEnabled, "RateLimiting:WindowSeconds");
        ValidateSeconds(timeoutSeconds, timeoutEnabled, "DownstreamTimeout:Seconds");

        const string suffix = "/{everything}";
        var prefixes = configuration.GetSection("Routes").GetChildren()
            .Select(route => route["UpstreamPathTemplate"])
            .Where(path => path is not null && path.EndsWith(suffix, StringComparison.Ordinal))
            .Select(path => new PathString(path![..^suffix.Length])).ToArray();
        return new GatewayTrafficPolicy
        {
            RateLimitingEnabled = rateEnabled,
            PermitLimit = permitLimit,
            WindowSeconds = windowSeconds,
            DownstreamTimeoutSeconds = timeoutEnabled ? timeoutSeconds : null,
            proxyPrefixes = prefixes
        };
    }

    private static void ValidateSeconds(int? seconds, bool required, string setting)
    {
        // Cancellation/timer range is a runtime constraint, never a business default.
        if ((required && seconds is null) || seconds is <= 0
            || (seconds.HasValue && TimeSpan.FromSeconds(seconds.Value).TotalMilliseconds > uint.MaxValue - 1))
            throw new InvalidOperationException($"{setting} must be a positive supported timer duration and supplied when enabled.");
    }

    public bool IsProxyRequest(PathString path) =>
        // The signed provider callback must not share the opt-in browser bucket.
        !path.Equals(new PathString("/billing-payment/api/billing/payos/webhook"))
        && proxyPrefixes.Any(prefix => path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase));

    public void ConfigureRateLimiter(RateLimiterOptions options)
    {
        if (!RateLimitingEnabled) return;
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        // No trustworthy IAM/proxy identity exists here. One shared process-local
        // bucket avoids spoofable keys and unbounded caller-controlled partitions.
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ =>
            RateLimitPartition.GetFixedWindowLimiter("public-proxy", _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = PermitLimit!.Value,
                Window = TimeSpan.FromSeconds(WindowSeconds!.Value),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
        options.OnRejected = (context, _) =>
        {
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                context.HttpContext.Response.Headers.RetryAfter =
                    Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
            return ValueTask.CompletedTask;
        };
    }

    public void ConfigureTimeout(IServiceProvider services)
    {
        if (DownstreamTimeoutSeconds is not { } seconds) return;
        // Reuse Ocelot 24.0.1's public transport timeout knob before its first send.
        // Its linked cancellation distinguishes timeout from caller cancellation;
        // no retry, QoS/circuit-breaker provider or custom buffering is introduced.
        if (services.GetRequiredService<IMessageInvokerPool>() is not MessageInvokerPool pool)
            throw new InvalidOperationException("Configured downstream timeout requires the supported Ocelot message invoker pool.");
        pool.RequestTimeoutSeconds = seconds;
    }
}
