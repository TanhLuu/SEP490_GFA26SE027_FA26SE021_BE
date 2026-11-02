using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
public static class InvitationRules
{
    public static MembershipInvitationStatus EffectiveStatus(MembershipInvitation invitation, DateTimeOffset now) => invitation.Status == MembershipInvitationStatus.PENDING && invitation.ExpiresAt <= now ? MembershipInvitationStatus.EXPIRED : invitation.Status;
    public static bool Transition(MembershipInvitationStatus from, MembershipInvitationStatus to) => from == MembershipInvitationStatus.PENDING && to is MembershipInvitationStatus.ACCEPTED or MembershipInvitationStatus.DECLINED or MembershipInvitationStatus.CANCELLED or MembershipInvitationStatus.EXPIRED;
}
