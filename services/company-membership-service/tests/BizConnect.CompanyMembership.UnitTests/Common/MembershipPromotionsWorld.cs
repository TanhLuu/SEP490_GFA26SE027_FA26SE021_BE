using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;

namespace BizConnect.CompanyMembership.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class MembershipPromotionsWorld
{
    internal readonly FakeCompanyStore Store=new();
    internal readonly TestActor Actor=new();
    internal readonly TestClock Clock=new();
    internal MembershipPromotionActions Actions() => new(Store,Actor,Clock,Store);
    internal MembershipPackagePromotion Seed(MembershipPackage package,bool future=false) => Store.Seed(new MembershipPackagePromotion { PromotionId=Guid.NewGuid(),TenantId=TestData.TenantId,PackageId=package.PackageId,Name="Seasonal offer",DiscountType=PromotionDiscountType.PERCENT,DiscountValue=10,AppliesToNewPurchase=true,AppliesToRenewal=true,StartsAt=future ? TestData.Now.AddDays(1) : TestData.Now.AddDays(-1),EndsAt=TestData.Now.AddDays(7),CreatedAt=TestData.Now.AddDays(-2),UpdatedAt=TestData.Now.AddDays(-2) });
}
