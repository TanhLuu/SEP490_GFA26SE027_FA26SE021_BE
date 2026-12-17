namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>
/// Package capabilities belong to the tenant, not the member. Within one evaluation a decision is reused for at most
/// <see cref="Reuse"/> (the platform's own validity for a decision) instead of being asked again for every member.
/// A failed or cancelled read is never reused.
/// </summary>
public sealed class CapabilityMemo(TimeProvider clock)
{
    public static readonly TimeSpan Reuse = TimeSpan.FromSeconds(10);
    private readonly Dictionary<(Guid Tenant, string Code), (DateTimeOffset At, Task<bool> Enabled)> _decisions = new();

    public Task<bool> GetAsync(Guid tenant, string code, Func<Task<bool>> read)
    {
        var now = clock.GetUtcNow();
        lock (_decisions)
        {
            if (_decisions.TryGetValue((tenant, code), out var hit) && now - hit.At < Reuse && !hit.Enabled.IsFaulted && !hit.Enabled.IsCanceled)
                return hit.Enabled;
            var decision = read();
            _decisions[(tenant, code)] = (now, decision);
            return decision;
        }
    }
}
