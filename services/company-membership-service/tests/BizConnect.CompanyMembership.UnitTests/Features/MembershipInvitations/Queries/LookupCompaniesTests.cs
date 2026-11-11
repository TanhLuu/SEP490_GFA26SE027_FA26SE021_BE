using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.LookupCompanies;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Queries;

// FN-026-01 Send, view and cancel membership invitations
public sealed class LookupCompaniesTests
{
    private readonly MembershipInvitationsWorld _w = new();
    private FakeProjections Owners() => _owners ??=new(_w.Store);
    private FakeProjections? _owners;
    private MembershipApplicationActions Applications() => new(_w.Store,_w.Actor,_w.Clock,new FakeTenantValidation(),new FakeDocuments(),new FakeMemberships(_w.Store));
    private MembershipInvitationActions Actions() => new(Applications(),_w.Store,_w.Actor,_w.Clock,Owners(),_w.Delivery,_w.Store,new FakeMemberships(_w.Store));
    private void Business() { TestData.ApprovedBusiness(_w.Store); Owners().Owners[TestData.CompanyId]=new(TestData.CompanyId,TestData.AccountId,"owner@example.com","An Nguyen"); }

    [Fact, UnitCase("FN-026-01", "UTCID08", "B", Pre = "Company lookup needs at least 2 characters", Input = "Search 'a'",
        Return = "Directory not read", Exception = "BusinessException 400 INVALID_SEARCH")]
    public async Task FN026_01_UTCID08_ShortSearchDoesNotEnumerateDirectory()
    {
        await Expect.Failure(() => new LookupCompaniesQueryHandler(Actions(), _w.Store, _w.Actor, _w.Clock, Owners(), _w.Store).Handle(new(TestData.TenantId, "a", 1, 10), default), "INVALID_SEARCH");
        Assert.Empty(Owners().OwnerCalls);
        Assert.Equal(0, _w.Store.Reads);
    }
}
