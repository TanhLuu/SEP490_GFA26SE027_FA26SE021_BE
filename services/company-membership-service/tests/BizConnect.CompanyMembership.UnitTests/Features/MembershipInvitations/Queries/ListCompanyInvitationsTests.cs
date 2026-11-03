using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListCompanyInvitations;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Queries;

// FN-026-02 Accept or decline an invitation (Business)
public sealed class ListCompanyInvitationsTests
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

    [Fact, UnitCase("FN-026-02", "UTCID06", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN026_02_UTCID06_ReturnsScopedInvitationWithCompanyName()
    {
        var row = Seed();

        var result = await new ListCompanyInvitationsQueryHandler(new MembershipDisplayReaderActions(_w.Store, _w.Clock), Actions(), _w.Actor, _w.Clock, new FakeMemberships(_w.Store)).Handle(new(TestData.CompanyId, MembershipInvitationStatus.PENDING, 1, 10), default);

        Assert.Equal((row.InvitationId, "Hoa Binh Trading"), (Assert.Single(result.Items).Invitation.InvitationId, result.Items[0].CompanyName));
        Assert.Equal(1, result.Total);
        Assert.Equal(0, _w.Store.Saves);
    }
}
