using System.Collections.Concurrent;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiTenantUsage;
/// <summary>Statistics pages kept 60 seconds in this instance. The shared read cache does not fit: every Platform write
/// (background workers write every few seconds) rotates it, while these figures come from AI and Company. Requests for a
/// page being built wait for the same build; a failed build is not kept.</summary>
public sealed class AiTenantUsagePageCache(TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);
    private readonly ConcurrentDictionary<string, Entry> _pages = new(StringComparer.Ordinal);

    private sealed record Entry(DateTimeOffset Expires, Lazy<Task<AiTenantUsagePage>> Page);

    public async Task<AiTenantUsagePage> GetOrBuildAsync(string key, Func<Task<AiTenantUsagePage>> build)
    {
        var now = clock.GetUtcNow();
        foreach (var stale in _pages.Where(page => page.Value.Expires <= now))
            _pages.TryRemove(stale);
        var entry = _pages.GetOrAdd(key, _ => new(now + Lifetime, new(build)));
        try
        {
            return await entry.Page.Value;
        }
        catch
        {
            _pages.TryRemove(new(key, entry));
            throw;
        }
    }
}
