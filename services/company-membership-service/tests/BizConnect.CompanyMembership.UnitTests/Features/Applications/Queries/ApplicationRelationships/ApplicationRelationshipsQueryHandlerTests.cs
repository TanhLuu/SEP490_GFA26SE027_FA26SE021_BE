using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ApplicationRelationships;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Queries.ApplicationRelationships;

public sealed class ApplicationRelationshipsQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private MembershipApplication Seed(MembershipApplicationStatus status=MembershipApplicationStatus.SUBMITTED)
    {
        TestData.ApprovedBusiness(_store);
        return _store.Seed(new MembershipApplication { ApplicationId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,Status=status,SubmittedByAccountId=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),SubmittedAt=status==MembershipApplicationStatus.SUBMITTED ? TestData.Now.AddHours(-1) : null,ExpiresAt=status==MembershipApplicationStatus.SUBMITTED ? TestData.Now.AddDays(29) : null,Version=2 });
    }

    [Fact]
    public async Task ExistingMembershipTakesPrecedenceOverOpenRequest()
    {
        Seed();
        var member = TestData.Member(_store);

        var result = await new ApplicationRelationshipsQueryHandler(_store, _actor, new TestClock()).Handle(new(TestData.CompanyId), default);
        var row = Assert.Single(result);

        Assert.Equal(member.MembershipId, row.MembershipId);
        Assert.Null(row.ApplicationId);
        Assert.Equal(0, _store.Saves);
    }

    [Fact]
    public async Task ARequestPastItsReviewDeadlineIsNoLongerShownAsWaiting()
    {
        Seed().ExpiresAt = TestData.Now.AddSeconds(-1);

        var result = await new ApplicationRelationshipsQueryHandler(_store, _actor, new TestClock()).Handle(new(TestData.CompanyId), default);

        Assert.Empty(result);
        Assert.Equal(0, _store.Saves);
    }
}
