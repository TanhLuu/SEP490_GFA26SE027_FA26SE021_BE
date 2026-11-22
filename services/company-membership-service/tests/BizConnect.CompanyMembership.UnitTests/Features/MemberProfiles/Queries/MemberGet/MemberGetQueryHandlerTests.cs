using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberGet;

namespace BizConnect.CompanyMembership.UnitTests.Features.MemberProfiles.Queries.MemberGet;

public sealed class MemberGetQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly FakeDocuments _files=new();
    private MemberProfileActions Actions() => new(_store,_actor,new FakeProjections(_store),_files);

    [Fact]
    public async Task MembershipFromAnotherAssociationIsHidden()
    {
        TestData.ApprovedBusiness(_store);
        var member = TestData.Member(_store);
        member.TenantId = Guid.NewGuid();
        var owners = new FakeProjections(_store);

        await Expect.Failure(() => new MemberGetQueryHandler(Actions(), _store, owners).Handle(new(TestData.TenantId, member.MembershipId), default), "MEMBERSHIP_NOT_FOUND", status: 404);
        Assert.Empty(owners.OwnerCalls);
    }
}
