using System.Collections.Concurrent;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
/// <summary>Remembers, in memory only, the associations whose activation just failed. They step back for a moment and go
/// after the others, so one that keeps failing cannot hold up an association behind it. A restart simply tries them at once.</summary>
public sealed class ProvisioningRetries
{
    public static readonly TimeSpan Delay = TimeSpan.FromSeconds(30);
    private const int BatchSize = 20;
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> failures = new();

    /// <summary>The next associations to activate: first those that have not failed, then the failed ones, longest waiting first.</summary>
    public Guid[] Next(IReadOnlyCollection<Guid> ready, DateTimeOffset now)
    {
        // One that was activated or cancelled meanwhile is forgotten.
        foreach (var id in failures.Keys.Except(ready))
            failures.TryRemove(id, out _);
        return ready.Select(id => (Id: id, FailedAt: failures.TryGetValue(id, out var at) ? at : (DateTimeOffset?)null))
            .Where(x => x.FailedAt is null || x.FailedAt + Delay <= now)
            .OrderBy(x => x.FailedAt ?? DateTimeOffset.MinValue).ThenBy(x => x.Id)
            .Take(BatchSize).Select(x => x.Id).ToArray();
    }

    public void Failed(Guid tenantId, DateTimeOffset at) => failures[tenantId] = at;
}
