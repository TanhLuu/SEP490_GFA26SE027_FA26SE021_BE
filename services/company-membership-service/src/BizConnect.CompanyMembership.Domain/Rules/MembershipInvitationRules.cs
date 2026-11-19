using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Rules;

public static class MembershipInvitationRules
{
    public static MembershipInvitationStatus EffectiveStatus(MembershipInvitation invitation, DateTimeOffset now) => invitation.Status == MembershipInvitationStatus.PENDING && invitation.ExpiresAt <= now ? MembershipInvitationStatus.EXPIRED : invitation.Status;
}
