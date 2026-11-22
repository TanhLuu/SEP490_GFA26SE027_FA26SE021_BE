using System.Collections.Concurrent;

namespace BizConnect.CommunityEvent.Infrastructure.External;

/// <summary>Shares only overlapping reads for the same tenant. Completed results are never cached:
/// the next request checks the owning service again, including after suspension or dependency failure.</summary>
public sealed class ConcurrentTenantStatusReads
{
    private readonly ConcurrentDictionary<Guid, Lazy<Task<string>>> pending = new();

    public async Task<string> ReadAsync(Guid tenant, Func<Task<string>> read, CancellationToken ct)
    {
        var mine = new Lazy<Task<string>>(read, LazyThreadSafetyMode.ExecutionAndPublication);
        var shared = pending.GetOrAdd(tenant, mine);
        if (!ReferenceEquals(mine, shared)) return await shared.Value.WaitAsync(ct);
        try { return await mine.Value; }
        finally { pending.TryRemove(new KeyValuePair<Guid, Lazy<Task<string>>>(tenant, mine)); }
    }
}
