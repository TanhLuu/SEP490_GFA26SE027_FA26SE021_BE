using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications;

namespace BizConnect.CompanyMembership.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class MembershipApplicationWorld
{
    internal readonly FakeCompanyStore Store=new();
    internal readonly TestActor Actor=new();
    internal readonly TestClock Clock=new();
    internal readonly FakeTenantValidation Tenants=new();
    internal readonly FakeDocuments Files=new();
    internal MembershipApplicationActions Actions() => new(Store,Actor,Clock,Tenants,Files,new FakeMemberships(Store));
    internal MembershipApplication Seed(MembershipApplicationStatus status=MembershipApplicationStatus.SUBMITTED)
    {
        TestData.ApprovedBusiness(Store);
        return Store.Seed(new MembershipApplication { ApplicationId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,Status=status,SubmittedByAccountId=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),SubmittedAt=status==MembershipApplicationStatus.SUBMITTED ? TestData.Now.AddHours(-1) : null,ExpiresAt=status==MembershipApplicationStatus.SUBMITTED ? TestData.Now.AddDays(29) : null,Version=2 });
    }
}
