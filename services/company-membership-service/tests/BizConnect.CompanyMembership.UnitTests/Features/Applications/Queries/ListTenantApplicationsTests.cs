using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Queries;

// FN-025-02 View and review join applications (AA)
public sealed class ListTenantApplicationsTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private MembershipApplication Seed(MembershipApplicationStatus status=MembershipApplicationStatus.SUBMITTED)
    {
        TestData.ApprovedBusiness(_store);
        return _store.Seed(new MembershipApplication { ApplicationId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,Status=status,SubmittedByAccountId=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),SubmittedAt=status==MembershipApplicationStatus.SUBMITTED ? TestData.Now.AddHours(-1) : null,Version=2 });
    }

    [Fact, UnitCase("FN-025-02", "UTCID06", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN025_02_UTCID06_ReturnsNamedAssociationReviewPage()
    {
        var row = Seed();

        var result = await new ListTenantApplicationsQueryHandler(new MembershipDisplayReaderActions(_store, _clock), _actor, new FakeMemberships(_store)).Handle(new(TestData.TenantId, MembershipApplicationStatus.SUBMITTED, null, 1, 10), default);

        Assert.Equal((row.ApplicationId, "Hoa Binh Trading"), (Assert.Single(result.Items).ApplicationId, result.Items[0].CompanyName));
        Assert.Equal(0, _store.Saves);
    }
}
