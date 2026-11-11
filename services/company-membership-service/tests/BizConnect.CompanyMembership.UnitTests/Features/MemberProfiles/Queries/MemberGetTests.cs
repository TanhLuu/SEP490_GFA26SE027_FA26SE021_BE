using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberGet;

namespace BizConnect.CompanyMembership.UnitTests.Features.MemberProfiles.Queries;

// FN-030-01 View member list, profile and history
public sealed class MemberGetTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly FakeDocuments _files=new();
    private MemberProfileActions Actions() => new(_store,_actor,new FakeProjections(_store),_files);

    [Fact, UnitCase("FN-030-01", "UTCID07", "A", Pre = "Membership belongs to another association", Input = "AA opens the member profile",
        Return = "Nothing shown; owner not looked up", Exception = "BusinessException 404 MEMBERSHIP_NOT_FOUND")]
    public async Task FN030_01_UTCID07_MembershipFromAnotherAssociationIsHidden()
    {
        TestData.ApprovedBusiness(_store);
        var member = TestData.Member(_store);
        member.TenantId = Guid.NewGuid();
        var owners = new FakeProjections(_store);

        await Expect.Failure(() => new MemberGetQueryHandler(Actions(), _store, owners).Handle(new(TestData.TenantId, member.MembershipId), default), "MEMBERSHIP_NOT_FOUND", status: 404);
        Assert.Empty(owners.OwnerCalls);
    }
}
