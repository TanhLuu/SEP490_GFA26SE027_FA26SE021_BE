using System.Collections.Concurrent;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.Caching;

namespace BizConnect.B2BNetworking.Infrastructure.External;

/// <summary>
/// The AI pause and "switched off" state shared by every B2B instance through Redis control: what one instance learns
/// from the AI Service applies to the others. A "not set" answer is reused for a few seconds, so matching runs and the
/// sweep normally cost no Redis call; without Redis (off or unreachable) each instance keeps its own local view.
/// </summary>
public sealed class SharedMatchingAvailability(RedisRuntime redis) : IMatchingAvailability
{
    private static readonly TimeSpan Recheck = TimeSpan.FromSeconds(5);
    private readonly MatchingAvailability _local = new();
    private readonly ConcurrentDictionary<string, long> _clearUntil = new(StringComparer.Ordinal);

    public Task<bool> PausedAsync(DateTimeOffset now, CancellationToken ct) => ActiveAsync(MatchingAvailability.PauseKey, now, ct);

    public Task FailedAsync(DateTimeOffset now, TimeSpan pause, CancellationToken ct) => SetAsync(MatchingAvailability.PauseKey, now, pause, ct);

    public async Task<bool> OffAsync(Guid tenant, DateTimeOffset now, CancellationToken ct) =>
        await ActiveAsync(MatchingAvailability.OffKey, now, ct) || await ActiveAsync(MatchingAvailability.TenantOffKey(tenant), now, ct);

    public Task TurnedOffAsync(Guid? tenant, DateTimeOffset now, TimeSpan recheck, CancellationToken ct) =>
        SetAsync(tenant is { } id ? MatchingAvailability.TenantOffKey(id) : MatchingAvailability.OffKey, now, recheck, ct);

    public async Task RecoveredAsync(Guid tenant, CancellationToken ct)
    {
        // Only a state this instance knew about is cleared in Redis; otherwise a success costs no Redis call.
        foreach (var key in MatchingAvailability.RecoveryKeys(tenant))
            if (_local.Clear(key)) await redis.FlagClearAsync(key, ct);
    }

    private async Task<bool> ActiveAsync(string key, DateTimeOffset now, CancellationToken ct)
    {
        if (_local.Active(key, now)) return true;
        if (_clearUntil.TryGetValue(key, out var until) && now.UtcTicks < until) return false;
        if (await redis.FlagRemainingAsync(key, ct) is { } left && left > TimeSpan.Zero)
        {
            _local.Set(key, now, left);
            return true;
        }
        _clearUntil[key] = (now + Recheck).UtcTicks;
        return false;
    }

    private async Task SetAsync(string key, DateTimeOffset now, TimeSpan ttl, CancellationToken ct)
    {
        _local.Set(key, now, ttl);
        _clearUntil.TryRemove(key, out _);
        await redis.FlagSetAsync(key, ttl, ct);
    }
}
