using System.Collections.Concurrent;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>
/// What B2B knows about the AI Service between matching runs. A failure "pauses" AI briefly, so the next runs answer
/// with the basic ranking at once instead of each waiting for the same outage. AI switched "off" on purpose (provider,
/// model or an association's AI policy) lasts until AI answers again: background runs stop calling it and every
/// AI-verified list is replaced by a basic one.
/// </summary>
public interface IMatchingAvailability
{
    Task<bool> PausedAsync(DateTimeOffset now, CancellationToken ct);
    Task FailedAsync(DateTimeOffset now, TimeSpan pause, CancellationToken ct);
    /// <summary>AI is switched off for every association, or for this one.</summary>
    Task<bool> OffAsync(Guid tenant, DateTimeOffset now, CancellationToken ct);
    /// <param name="tenant">The association whose AI policy is off; null when AI is off for all of them.</param>
    Task TurnedOffAsync(Guid? tenant, DateTimeOffset now, TimeSpan recheck, CancellationToken ct);
    /// <summary>Called after every successful AI answer; cheap when nothing was paused or off.</summary>
    Task RecoveredAsync(Guid tenant, CancellationToken ct);
}

/// <summary>B2B codes for an AI Service that was switched off on purpose, as opposed to failing.</summary>
public static class MatchingAvailabilityCodes
{
    public const string Disabled = "AI_MATCHING_DISABLED";
    public const string TenantDisabled = "AI_MATCHING_TENANT_DISABLED";
    public const string NotConfigured = "AI_MATCHING_NOT_CONFIGURED";

    public static bool Off(string? code) => code is Disabled or TenantDisabled or NotConfigured;
    public static bool TenantOnly(string? code) => code == TenantDisabled;
}

/// <summary>The state as seen by this process only (no Redis, tests); also the local view of the shared state.</summary>
public sealed class MatchingAvailability : IMatchingAvailability
{
    public const string PauseKey = "ai-matching-paused";
    public const string OffKey = "ai-matching-off";
    public static string TenantOffKey(Guid tenant) => $"{OffKey}:{tenant:N}";
    public static string[] RecoveryKeys(Guid tenant) => [PauseKey, OffKey, TenantOffKey(tenant)];

    private readonly ConcurrentDictionary<string, long> _until = new(StringComparer.Ordinal);

    public bool Active(string key, DateTimeOffset now) => _until.TryGetValue(key, out var until) && now.UtcTicks < until;
    public void Set(string key, DateTimeOffset now, TimeSpan ttl) => _until[key] = (now + ttl).UtcTicks;
    /// <summary>True when the key had been set since it was last cleared (even if it already expired).</summary>
    public bool Clear(string key) => _until.TryRemove(key, out _);

    public bool Paused(DateTimeOffset now) => Active(PauseKey, now);

    public Task<bool> PausedAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult(Paused(now));
    public Task FailedAsync(DateTimeOffset now, TimeSpan pause, CancellationToken ct) { Set(PauseKey, now, pause); return Task.CompletedTask; }
    public Task<bool> OffAsync(Guid tenant, DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult(Active(OffKey, now) || Active(TenantOffKey(tenant), now));
    public Task TurnedOffAsync(Guid? tenant, DateTimeOffset now, TimeSpan recheck, CancellationToken ct)
    {
        Set(tenant is { } id ? TenantOffKey(id) : OffKey, now, recheck);
        return Task.CompletedTask;
    }
    public Task RecoveredAsync(Guid tenant, CancellationToken ct)
    {
        foreach (var key in RecoveryKeys(tenant)) Clear(key);
        return Task.CompletedTask;
    }
}
