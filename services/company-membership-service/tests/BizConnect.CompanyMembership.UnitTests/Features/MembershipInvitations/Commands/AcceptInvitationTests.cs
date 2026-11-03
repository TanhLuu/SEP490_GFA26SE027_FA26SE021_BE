using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.AcceptInvitation;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Commands;

// FN-026-02 Accept or decline an invitation (Business)
public sealed class AcceptInvitationTests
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

    private Task<InvitationAcceptanceView> Accept(MembershipInvitation row) =>
        new AcceptInvitationCommandHandler(Actions()).Handle(new(TestData.CompanyId, row.InvitationId), default);

    [Fact, UnitCase("FN-026-02", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN026_02_UTCID01_AcceptsAndSubmitsApprovedDossierAtomically()
    {
        var row = Seed();

        var result = await Accept(row);

        Assert.Equal(MembershipInvitationStatus.ACCEPTED, result.Invitation.EffectiveStatus);
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, result.Application.Application.Status);
        Assert.Equal(row.InvitationId, result.Application.Application.InvitationId);
        Assert.Empty(_w.Store.Rows<Membership>());
        Assert.Single(_w.Store.Rows<MembershipApplication>());
    }

    [Fact, UnitCase("FN-026-02", "UTCID02", "B", Pre = "Invitation expires exactly now", Input = "Valid request",
        Return = "Expiry persisted, no application", Exception = "BusinessException:409")]
    public async Task FN026_02_UTCID02_ExpiredInvitationIsPersistedBeforeRejection()
    {
        var row = Seed();
        row.ExpiresAt = TestData.Now;

        await Expect.Failure(() => Accept(row), "INVITATION_EXPIRED");
        Assert.Equal(MembershipInvitationStatus.EXPIRED, _w.Store.Rows<MembershipInvitation>().Single().Status);
        Assert.Empty(_w.Store.Rows<MembershipApplication>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-026-02", "UTCID03", "A", Pre = "Caller owns another company", Input = "Valid request",
        Return = "No response or application", Exception = "BusinessException:403")]
    public async Task FN026_02_UTCID03_AnotherOwnerCannotAccept()
    {
        var row = Seed();
        _w.Actor.Company = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<BusinessException>(() => Accept(row));

        Assert.Equal(403, error.Status);
        Assert.Equal(MembershipInvitationStatus.PENDING, _w.Store.Rows<MembershipInvitation>().Single().Status);
        Assert.Equal(0, _w.Store.Saves);
    }
}
