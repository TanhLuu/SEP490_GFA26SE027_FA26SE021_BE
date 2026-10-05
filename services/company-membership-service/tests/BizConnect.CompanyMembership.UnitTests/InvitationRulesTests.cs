using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;

public sealed class InvitationRulesTests
{
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void ExpiryAndTransitions_AreClosed_AndCallerCannotAssignProvenanceOrSystemFields()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var from in Enum.GetValues<MembershipInvitationStatus>())
        foreach (var to in Enum.GetValues<MembershipInvitationStatus>())
            Assert.Equal(from == MembershipInvitationStatus.PENDING && to is MembershipInvitationStatus.ACCEPTED or MembershipInvitationStatus.DECLINED or MembershipInvitationStatus.CANCELLED or MembershipInvitationStatus.EXPIRED,
                InvitationRules.Transition(from, to));
        var invitation = new MembershipInvitation { Status = MembershipInvitationStatus.PENDING };
        Assert.Equal(MembershipInvitationStatus.PENDING, InvitationRules.EffectiveStatus(invitation, now));
        invitation.ExpiresAt = now.AddSeconds(1);
        Assert.Equal(MembershipInvitationStatus.PENDING, InvitationRules.EffectiveStatus(invitation, now));
        invitation.ExpiresAt = now;
        Assert.Equal(MembershipInvitationStatus.EXPIRED, InvitationRules.EffectiveStatus(invitation, now));
        foreach (var terminal in Enum.GetValues<MembershipInvitationStatus>().Where(x => x != MembershipInvitationStatus.PENDING))
        { invitation.Status = terminal; Assert.Equal(terminal, InvitationRules.EffectiveStatus(invitation, now)); }
        Assert.Empty(typeof(InvitationCommand).GetProperties());
        Assert.DoesNotContain("InvitationId", typeof(ApplicationCreateInput).GetProperties().Select(x => x.Name));
        Assert.DoesNotContain("InvitationId", typeof(ApplicationUpdateInput).GetProperties().Select(x => x.Name));
        foreach (var forbidden in new[] { "InvitationId", "Status", "InvitedByAccountId", "RespondedByAccountId", "RespondedAt" })
            Assert.DoesNotContain(forbidden, typeof(InvitationCreateInput).GetProperties().Select(x => x.Name));
    }
}
