using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanySnapshot;

namespace BizConnect.CompanyMembership.UnitTests.Features.B2B.Queries;

// FN-020-03 Configure and view public profile
public sealed class GetB2BCompanySnapshotTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact, UnitCase("FN-020-03", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN020_03_UTCID03_ProjectsCompanyAndMembershipOwnerVersions()
    {
        var member = Seed();
        var source = new FakeProjections(_store);

        var result = await new GetB2BCompanySnapshotQueryHandler(source).Handle(new(TestData.CompanyId), default);

        Assert.Equal((TestData.CompanyId, 3L), (result.CompanyId, result.SourceVersion));
        Assert.Equal(member.MembershipId, Assert.Single(result.Memberships).MembershipId);
        Assert.Equal(0, _store.Saves);
    }
}
