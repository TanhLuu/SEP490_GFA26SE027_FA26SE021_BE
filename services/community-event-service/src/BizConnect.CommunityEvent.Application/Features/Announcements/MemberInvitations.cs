using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.Application.Features.Announcements;
/// <summary>Whether members can open what a notice invites them to.</summary>
public enum MemberReach
{
    Open,
    /// <summary>The association is suspended, or not operating yet: the invitation waits.</summary>
    Waiting,
    /// <summary>The association is closed, or was closed after the invitation was due: a reopening does not bring it back.</summary>
    Ended
}

/// <summary>
/// One rule for every notice that invites members to open or do something: it leaves only while the association operates.
/// Notices of something that happened to a registration, a payment, a vote or a survey (cancelled, confirmed, moved,
/// refund recorded) do not ask for this and are always delivered.
/// </summary>
public static class MemberInvitations
{
    public const string Waiting = "ASSOCIATION_NOT_ACTIVE";

    /// <remarks>An unavailable answer throws: the message is kept and tried again.</remarks>
    public static async Task<MemberReach> ReachAsync(ICommunityPackagePolicy tenants, Guid tenant, DateTimeOffset dueAt, CancellationToken ct) =>
        Reach(await tenants.StandingAsync(tenant, ct), dueAt);

    /// <param name="dueAt">When the invitation was to leave. One of a survey that opens after the reopening is still good.</param>
    public static MemberReach Reach(TenantStanding standing, DateTimeOffset dueAt) => standing.LastClosedAt >= dueAt ? MemberReach.Ended : standing.Status switch
    {
        "ACTIVE" => MemberReach.Open,
        "CLOSED" or "NOT_FOUND" => MemberReach.Ended,
        _ => MemberReach.Waiting
    };

    /// <summary>Finishes the message without sending when the invitation is out of date or the association is closed, or
    /// puts it off while the association does not operate. Returns false when it is to be sent now.</summary>
    public static bool Settled(OutboxMessage message, bool outOfDate, MemberReach reach, DateTimeOffset now, TimeSpan? checkAgain = null)
    {
        if (!outOfDate && reach == MemberReach.Open)
            return false;
        if (outOfDate || reach == MemberReach.Ended)
            OutboxMessageRules.MarkPublished(message, now);
        else
            OutboxMessageRules.Postpone(message, Waiting, now, checkAgain ?? TimeSpan.FromMinutes(5));
        return true;
    }
}
