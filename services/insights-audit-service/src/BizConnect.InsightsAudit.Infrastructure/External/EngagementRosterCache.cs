using System.Collections.Concurrent;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>
/// The association's member list, kept for a few seconds: opening the page, changing a filter or page, refreshing a member
/// and "AI phân tích" each need it, and it changes far less often than they happen. A failed read is never kept.
/// </summary>
public sealed class EngagementRosterCache(TimeProvider clock, TimeSpan lifetime)
{
    private readonly ConcurrentDictionary<Guid, (DateTimeOffset At, IReadOnlyList<EngagementMember> Members)> _rosters = new();

    public async Task<IReadOnlyList<EngagementMember>> GetAsync(Guid tenant, Func<Task<IReadOnlyList<EngagementMember>>> read)
    {
        var now = clock.GetUtcNow();
        if (lifetime > TimeSpan.Zero && _rosters.TryGetValue(tenant, out var hit) && now - hit.At < lifetime && now >= hit.At)
            return hit.Members;
        var members = await read();
        if (lifetime > TimeSpan.Zero) _rosters[tenant] = (now, members);
        return members;
    }
}
