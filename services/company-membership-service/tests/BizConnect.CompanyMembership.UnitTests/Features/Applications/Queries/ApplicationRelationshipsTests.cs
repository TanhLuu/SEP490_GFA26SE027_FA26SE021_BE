using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ApplicationRelationships;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Queries;

// FN-025-01 View options and submit a membership application
public sealed class ApplicationRelationshipsTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private MembershipApplication Seed(MembershipApplicationStatus status=MembershipApplicationStatus.SUBMITTED)
    {
        TestData.ApprovedBusiness(_store);
        return _store.Seed(new MembershipApplication { ApplicationId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,Status=status,SubmittedByAccountId=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),SubmittedAt=status==MembershipApplicationStatus.SUBMITTED ? TestData.Now.AddHours(-1) : null,Version=2 });
    }

    [Fact, UnitCase("FN-025-01", "UTCID03", "N", Pre = "Company is already a member; an old open draft also exists", Input = "List relationships with associations",
        Return = "One row per association showing the membership, not the draft", Exception = "None")]
    public async Task FN025_01_UTCID03_ExistingMembershipTakesPrecedenceOverOpenDraft()
    {
        Seed(MembershipApplicationStatus.DRAFT);
        var member = TestData.Member(_store);

        var result = await new ApplicationRelationshipsQueryHandler(_store, _actor).Handle(new(TestData.CompanyId), default);
        var row = Assert.Single(result);

        Assert.Equal(member.MembershipId, row.MembershipId);
        Assert.Null(row.ApplicationId);
        Assert.Equal(0, _store.Saves);
    }
}
