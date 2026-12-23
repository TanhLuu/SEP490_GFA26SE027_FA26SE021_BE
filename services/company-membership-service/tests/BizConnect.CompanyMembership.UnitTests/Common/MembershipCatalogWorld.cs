using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;

namespace BizConnect.CompanyMembership.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class MembershipCatalogWorld
{
    internal readonly FakeCompanyStore Store=new();
    internal readonly TestActor Actor=new();
    internal readonly TestClock Clock=new();
    internal readonly FakeTenantValidation Tenants=new();
    internal readonly FakePlatformQuota Quota=new();
    internal readonly FakeBilling Billing=new();
    internal MembershipPromotionActions Promotions() => new(Store,Actor,Clock,Store);
    internal MembershipCatalogActions Actions() => new(Promotions(),Store,Actor,Clock,Tenants,new FakeMemberships(Store),Quota);
}
