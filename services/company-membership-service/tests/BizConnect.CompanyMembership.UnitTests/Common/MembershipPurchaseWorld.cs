using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;

namespace BizConnect.CompanyMembership.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class MembershipPurchaseWorld
{
    internal readonly FakeCompanyStore Store=new();
    internal readonly TestActor Actor=new();
    internal readonly TestClock Clock=new();
    internal readonly FakeBilling Billing=new();
    internal readonly FakePlatformQuota Quota=new();
    internal readonly FakeTenantValidation Tenants=new();
    internal FakeMemberships Members() => new(Store);
    internal MembershipAllowanceActions Allowances() => new(Store,Actor,Clock,Tenants,Quota);
    internal MembershipQuotaGuardActions Guard() => new(Store,Quota,Store);
    internal MembershipPackageActions Actions() => new(new MembershipPromotionActions(Store,Actor,Clock,Store),Allowances(),Guard(),Store,Actor,Clock,Billing,Tenants,Members());
}
