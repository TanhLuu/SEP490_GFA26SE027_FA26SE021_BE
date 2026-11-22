using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public static partial class TestData
{
    public static MembershipPackage Package(FakeCompanyStore store,decimal price=100_000)
    {
        var package=new MembershipPackage { PackageId=Guid.NewGuid(),TenantId=TenantId,Code="STANDARD",Name="Standard",Price=price,BillingCycle="YEARLY",Status=ActiveStatus.ACTIVE,CurrentVersion=1,CreatedAt=Now.AddMonths(-1),UpdatedAt=Now.AddMonths(-1) };
        var version=new MembershipPackageVersion { PackageVersionId=Guid.NewGuid(),PackageId=package.PackageId,Version=1,Name=package.Name,Price=price,BillingCycle="YEARLY",AiQuestionsPerMonth=10,ConnectionRequestsPerMonth=5,MeetingRequestsPerMonth=5,MaxOpenBusinessNeeds=2,CreatedAt=package.CreatedAt };
        package.CurrentVersionId=version.PackageVersionId; store.Seed(version); return store.Seed(package);
    }
    public static BusinessRegistration ApprovedBusiness(FakeCompanyStore store)
    {
        if(!store.Rows<Company>().Any(c=>c.CompanyId==CompanyId)) store.Seed(Company());
        return store.Seed(new BusinessRegistration { RegistrationId=Guid.NewGuid(),CompanyId=CompanyId,ApplicantAccountId=AccountId,Status=BusinessRegistrationStatus.APPROVED,ReviewedAt=Now.AddDays(-30),CreatedAt=Now.AddDays(-40),UpdatedAt=Now.AddDays(-30),Version=3 });
    }
    public static Membership Member(FakeCompanyStore store,MembershipPackage? package=null,MembershipStatus status=MembershipStatus.ACTIVE)
    {
        package ??=Package(store);
        var invoice=Guid.NewGuid();
        var member=store.Seed(new Membership { MembershipId=Guid.NewGuid(),TenantId=TenantId,CompanyId=CompanyId,PackageId=package.PackageId,SourceType=MembershipSourceType.APPLICATION,SourceId=Guid.NewGuid(),Status=status,StartsAt=Now.AddMonths(-1),EndsAt=Now.AddMonths(11),ActivatedAt=Now.AddMonths(-1),BillingInvoiceId=invoice,CreatedAt=Now.AddMonths(-1),UpdatedAt=Now.AddMonths(-1),Version=2 });
        store.Seed(new MembershipPackageSubscription { SubscriptionId=Guid.NewGuid(),MembershipId=member.MembershipId,PackageVersionId=package.CurrentVersionId!.Value,ClientRequestId=Guid.NewGuid(),BillingInvoiceId=invoice,Status=PackageSubscriptionStatus.PAID,DueAt=Now.AddMonths(-1).AddDays(14),StartsAt=member.StartsAt,EndsAt=member.EndsAt,CreatedAt=Now.AddMonths(-1) });
        return member;
    }
}
