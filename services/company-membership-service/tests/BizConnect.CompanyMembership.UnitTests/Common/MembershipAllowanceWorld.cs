using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;

namespace BizConnect.CompanyMembership.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class MembershipAllowanceWorld
{
    internal readonly FakeCompanyStore Store=new();
    internal readonly TestActor Actor=new();
    internal readonly TestClock Clock=new();
    internal readonly FakeTenantValidation Tenants=new();
    internal readonly FakePlatformQuota Quota=new();
    internal MembershipAllowanceActions Actions() => new(Store,Actor,Clock,Tenants,Quota);
    internal void Seed() { TestData.ApprovedBusiness(Store); TestData.Member(Store); }
    internal AllowanceConsumeInput Input(string key="request-1",long quantity=1,string code=PackageAllowances.Connections) => new(TestData.TenantId,TestData.CompanyId,code,quantity,key,code==PackageAllowances.AiQuestions ? "company-membership-service" : "b2b-networking-service","resource-1");
}
