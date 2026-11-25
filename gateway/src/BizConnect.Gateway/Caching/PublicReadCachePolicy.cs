using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Net.Http.Headers;

namespace BizConnect.Gateway.Caching;

/// <summary>
/// Short in-memory cache for anonymous public reads (association portal pages, news lists, tenant
/// sites), so repeated requests are answered by the Gateway without a downstream call. Only GET/HEAD
/// under <c>/{service}/api/public/</c> without credentials are cached, keyed by host, path and the
/// full query string; a downstream <c>no-store</c>/<c>private</c> response, a cookie or a non-200
/// status is never stored. Concurrent misses for one key share a single downstream request.
/// </summary>
public sealed class PublicReadCachePolicy(TimeSpan lifetime) : IOutputCachePolicy
{
    public const string Section = "PublicReadCache";
    private static readonly string[] Services = ["community-event", "company-membership", "platform-tenant"];

    /// <summary>Configured lifetime; 0 seconds disables the cache.</summary>
    public static TimeSpan Lifetime(IConfiguration configuration)
    {
        var seconds = configuration.GetValue<int?>(Section + ":Seconds") ?? 15;
        if (seconds is < 0 or > 300)
            throw new InvalidOperationException(Section + ":Seconds must be between 0 and 300.");
        return TimeSpan.FromSeconds(seconds);
    }

    public static bool IsCacheable(HttpRequest request)
    {
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)) return false;
        if (request.Headers.ContainsKey(HeaderNames.Authorization)) return false;
        var segments = request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        return segments.Length >= 4
            && Services.Contains(segments[0], StringComparer.OrdinalIgnoreCase)
            && string.Equals(segments[1], "api", StringComparison.OrdinalIgnoreCase)
            && string.Equals(segments[2], "public", StringComparison.OrdinalIgnoreCase);
    }

    public ValueTask CacheRequestAsync(OutputCacheContext context, CancellationToken cancellationToken)
    {
        var enabled = lifetime > TimeSpan.Zero && IsCacheable(context.HttpContext.Request);
        context.EnableOutputCaching = enabled;
        context.AllowCacheLookup = enabled;
        context.AllowCacheStorage = enabled;
        context.AllowLocking = enabled;
        context.ResponseExpirationTimeSpan = lifetime;
        context.CacheVaryByRules.VaryByHost = true;
        context.CacheVaryByRules.QueryKeys = "*";
        return ValueTask.CompletedTask;
    }

    public ValueTask ServeFromCacheAsync(OutputCacheContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;

    public ValueTask ServeResponseAsync(OutputCacheContext context, CancellationToken cancellationToken)
    {
        var response = context.HttpContext.Response;
        var cacheControl = response.Headers.CacheControl.ToString();
        if (response.StatusCode != StatusCodes.Status200OK
            || response.Headers.ContainsKey(HeaderNames.SetCookie)
            || cacheControl.Contains("no-store", StringComparison.OrdinalIgnoreCase)
            || cacheControl.Contains("private", StringComparison.OrdinalIgnoreCase))
            context.AllowCacheStorage = false;
        return ValueTask.CompletedTask;
    }
}
