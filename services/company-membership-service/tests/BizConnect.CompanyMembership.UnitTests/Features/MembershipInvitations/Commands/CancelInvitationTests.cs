using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CancelInvitation;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Commands;

// FN-026-01 Send, view and cancel membership invitations
public sealed class CancelInvitationTests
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

    [Fact, UnitCase("FN-026-01", "UTCID01", "N", Pre = "PENDING invitation", Input = "AA cancels it",
        Return = "Invitation CANCELLED under a tenant-scoped lock", Exception = "None")]
    public async Task FN026_01_UTCID01_CancelsPendingInvitationUnderScopedLock()
    {
        var row = Seed();
        var memberships = new FakeMemberships(_w.Store);

        var result = await new CancelInvitationCommandHandler(Actions(), _w.Store, _w.Actor, memberships).Handle(new(TestData.TenantId, row.InvitationId), default);

        Assert.Equal(MembershipInvitationStatus.CANCELLED, result.EffectiveStatus);
        Assert.Equal(("invitation", row.InvitationId, TestData.TenantId), Assert.Single(memberships.Locks));
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-026-01", "UTCID05", "A", Pre = "Invitation belongs to another association", Input = "AA cancels it",
        Return = "Invitation stays PENDING", Exception = "BusinessException 404 INVITATION_NOT_FOUND")]
    public async Task FN026_01_UTCID05_OtherAssociationCannotCancel()
    {
        var row = Seed();
        row.TenantId = Guid.NewGuid();

        await Expect.Failure(() => new CancelInvitationCommandHandler(Actions(), _w.Store, _w.Actor, new FakeMemberships(_w.Store)).Handle(new(TestData.TenantId, row.InvitationId), default), "INVITATION_NOT_FOUND", status: 404);
        Assert.Equal(MembershipInvitationStatus.PENDING, _w.Store.Rows<MembershipInvitation>().Single().Status);
        Assert.Equal(0, _w.Store.Saves);
    }
}
