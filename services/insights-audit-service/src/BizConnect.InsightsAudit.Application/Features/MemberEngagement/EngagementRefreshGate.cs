using System.Collections.Concurrent;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

/// <summary>
/// Keeps "Làm mới dữ liệu" affordable on one server: an association runs at most one refresh at a time, however many
/// administrators press it, and the whole service runs at most <c>maxConcurrent</c>. A refresh that cannot start now
/// keeps the last result. State is per process.
/// </summary>
public sealed class EngagementRefreshGate(int maxConcurrent = 2)
{
    private readonly ConcurrentDictionary<Guid, byte> _running = new();
    private readonly SemaphoreSlim _slots = new(Math.Max(1, maxConcurrent));

    public bool TryStart(Guid tenant)
    {
        if (!_running.TryAdd(tenant, 0))
            return false;
        if (_slots.Wait(0))
            return true;
        _running.TryRemove(tenant, out _);
        return false;
    }

    public void Finish(Guid tenant)
    {
        _running.TryRemove(tenant, out _);
        _slots.Release();
    }
}
