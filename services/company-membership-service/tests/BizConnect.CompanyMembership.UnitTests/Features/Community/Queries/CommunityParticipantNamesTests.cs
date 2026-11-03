using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Community.Queries.CommunityParticipantNames;

namespace BizConnect.CompanyMembership.UnitTests.Features.Community.Queries;

// FN-030-06 Read community eligibility and engagement projections
public sealed class CommunityParticipantNamesTests
{
    private readonly FakeCompanyStore _store=new();
    private Membership Seed(MembershipStatus status=MembershipStatus.ACTIVE)
    {
        _store.Seed(TestData.Company());
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),CompanyId=TestData.CompanyId,TenantId=TestData.TenantId,Status=status,CreatedAt=TestData.Now.AddDays(-30),UpdatedAt=TestData.Now,Version=2 });
    }

    [Fact, UnitCase("FN-030-06", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_06_UTCID01_CombinesScopedCompanyAndOwnerNames()
    {
        var member = Seed();
        var source = new FakeProjections(_store);
        source.Owners[TestData.CompanyId] = new(TestData.CompanyId, TestData.AccountId, "owner@example.com", "An Nguyen");

        var result = await new CommunityParticipantNamesQueryHandler(source, source).Handle(new(TestData.TenantId, new([member.MembershipId])), default);
        var row = Assert.Single(result);

        Assert.Equal((member.MembershipId, TestData.AccountId, "Hoa Binh Trading"), (row.MembershipId, row.AccountId, row.CompanyName));
    }

    [Fact, UnitCase("FN-030-06", "UTCID02", "B", Pre = "Valid stored state", Input = "No membership or company IDs",
        Return = "No owner lookup", Exception = "BusinessException:400")]
    public async Task FN030_06_UTCID02_EmptyDirectoryRequestIsRejected()
    {
        var source = new FakeProjections(_store);

        await Expect.Failure(() => new CommunityParticipantNamesQueryHandler(source, source).Handle(new(TestData.TenantId, new()), default), "INVALID_COMMUNITY_DIRECTORY_REQUEST");
        Assert.Empty(source.OwnerCalls);
    }
}
