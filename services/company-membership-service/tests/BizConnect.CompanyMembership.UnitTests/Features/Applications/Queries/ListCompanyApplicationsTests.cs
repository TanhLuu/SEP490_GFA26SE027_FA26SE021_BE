using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Queries;

// FN-025-01 View options and submit a membership application
public sealed class ListCompanyApplicationsTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private MembershipApplication Seed(MembershipApplicationStatus status=MembershipApplicationStatus.SUBMITTED)
    {
        TestData.ApprovedBusiness(_store);
        return _store.Seed(new MembershipApplication { ApplicationId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,Status=status,SubmittedByAccountId=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),SubmittedAt=status==MembershipApplicationStatus.SUBMITTED ? TestData.Now.AddHours(-1) : null,Version=2 });
    }

}
