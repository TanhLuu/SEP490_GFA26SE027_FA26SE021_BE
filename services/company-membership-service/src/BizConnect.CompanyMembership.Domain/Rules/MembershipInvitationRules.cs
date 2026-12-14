using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Rules;

public static class MembershipInvitationRules
{
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    /// <summary>Latest response deadline: the end of the 30th day in Vietnam time. It is also the default; the
    /// association may choose an earlier day.</summary>
    public static DateTimeOffset LatestDeadline(DateTimeOffset now) => ThirtiethDayEnd(now);

    /// <summary>The end of the 30th day after <paramref name="now"/> in Vietnam time (invitations and join requests).</summary>
    public static DateTimeOffset ThirtiethDayEnd(DateTimeOffset now)
    {
        var day = now.ToOffset(Vietnam).AddDays(30).Date;
        return new DateTimeOffset(day.AddDays(1).AddTicks(-1), Vietnam).ToUniversalTime();
    }

    public static MembershipInvitationStatus EffectiveStatus(MembershipInvitation invitation, DateTimeOffset now) => invitation.Status == MembershipInvitationStatus.PENDING && invitation.ExpiresAt <= now ? MembershipInvitationStatus.EXPIRED : invitation.Status;
}
