using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DeclineInvitation;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Commands;

// FN-026-02 Accept or decline an invitation
public sealed class DeclineInvitationTests
{
    private readonly MembershipInvitationsWorld _w = new();
    private FakeProjections Owners() => _owners ??=new(_w.Store);
    private FakeProjections? _owners;
    private MembershipApplicationActions Applications() => new(_w.Store,_w.Actor,_w.Clock,new FakeTenantValidation(),new FakeDocuments(),new FakeMemberships(_w.Store));
    private MembershipInvitationActions Actions() => new(Applications(),_w.Store,_w.Actor,_w.Clock,Owners(),_w.Delivery,_w.Store,new FakeMemberships(_w.Store));
    private void Business() { TestData.ApprovedBusiness(_w.Store); Owners().Owners[TestData.CompanyId]=new(TestData.CompanyId,TestData.AccountId,"owner@example.com","An Nguyen"); }
    private MembershipInvitation Seed(MembershipInvitationStatus status=MembershipInvitationStatus.PENDING)
    {
        Business(); return _w.Store.Seed(new MembershipInvitation { InvitationId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,InvitedByAccountId=TestData.AccountId,Status=status,ExpiresAt=TestData.Now.AddDays(7),CreatedAt=TestData.Now.AddDays(-1) });
    }

    [Fact, UnitCase("FN-026-02", "UTCID02", "N", Pre = "PENDING invitation", Input = "Owner declines",
        Return = "Invitation DECLINED by the owner; no application", Exception = "None")]
    public async Task FN026_02_UTCID02_RecordsOwnerDeclineWithoutApplication()
    {
        var row = Seed();

        var result = await new DeclineInvitationCommandHandler(Actions()).Handle(new(TestData.CompanyId, row.InvitationId), default);

        Assert.Equal(MembershipInvitationStatus.DECLINED, result.EffectiveStatus);
        Assert.Equal(TestData.AccountId, result.Invitation.RespondedByAccountId);
        Assert.Empty(_w.Store.Rows<MembershipApplication>());
        Assert.Equal(1, _w.Store.Saves);
    }
}
