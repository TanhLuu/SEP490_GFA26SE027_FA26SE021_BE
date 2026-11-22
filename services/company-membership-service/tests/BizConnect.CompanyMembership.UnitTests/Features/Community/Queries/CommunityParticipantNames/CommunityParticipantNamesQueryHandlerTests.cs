using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.CommunityParticipantNames;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries.CommunityParticipantNames;

public sealed class CommunityParticipantNamesQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact]
    public async Task EmptyDirectoryRequestIsRejected()
    {
        var source = new FakeProjections(_store);

        await Expect.Failure(() => new CommunityParticipantNamesQueryHandler(source, source).Handle(new(TestData.TenantId, new()), default), "INVALID_COMMUNITY_DIRECTORY_REQUEST");
        Assert.Empty(source.OwnerCalls);
    }
}
