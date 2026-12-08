using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.AcceptInvitation;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Commands.AcceptInvitation;

public sealed class AcceptInvitationCommandHandlerTests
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

    [Fact]
    public async Task AcceptsAndSubmitsApprovedDossierAtomically()
    {
        var row = Seed();

        var result = await Accept(row);

        Assert.Equal(MembershipInvitationStatus.ACCEPTED, result.Invitation.EffectiveStatus);
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, result.Application.Application.Status);
        Assert.Equal(row.InvitationId, result.Application.Application.InvitationId);
        Assert.Empty(_w.Store.Rows<Membership>());
        Assert.Single(_w.Store.Rows<MembershipApplication>());
    }
}
