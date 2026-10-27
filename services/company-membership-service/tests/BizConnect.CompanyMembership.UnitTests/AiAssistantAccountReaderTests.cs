using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class AiAssistantAccountReaderTests
{
    private sealed class Clock : TimeProvider
    { public override DateTimeOffset GetUtcNow() => new(2026, 10, 21, 0, 0, 0, TimeSpan.Zero); }
    private sealed class Billing : IBillingMembershipFeeClient
    {
        public BillingInvoiceReference? Invoice; public int Reads; public bool Fail;
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct) => throw new Exception("No mutation allowed");
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenant, Guid source, CancellationToken ct)
        { Reads++; if (Fail) throw new BusinessException(503, "BILLING_DEPENDENCY_UNAVAILABLE"); return Task.FromResult(Invoice); }
    }
    private sealed class Fixture
    {
        public Guid Tenant = Guid.NewGuid(), Company = Guid.NewGuid(), Actor = Guid.NewGuid();
        public readonly MembershipBenefitTests.Store Store = new();
        public readonly Billing Billing = new(); public readonly Clock Clock = new();
        public Membership Member; public MembershipPackageSubscription Term;
        public AiAssistantAccountReader Reader => new(Store, Clock, Billing, new AiUsageFixture());
        public Fixture()
        {
            Member = new() { MembershipId = Guid.NewGuid(), TenantId = Tenant, CompanyId = Company, Status = MembershipStatus.ACTIVE };
            Term = new() { SubscriptionId = Guid.NewGuid(), MembershipId = Member.MembershipId, PackageVersionId = Guid.NewGuid(),
                BillingInvoiceId = Guid.NewGuid(), Status = PackageSubscriptionStatus.PAID, StartsAt = Clock.GetUtcNow().AddDays(-1), EndsAt = Clock.GetUtcNow().AddMonths(1), CreatedAt = Clock.GetUtcNow().AddDays(-1) };
            Store.Rows.AddRange([new Company { CompanyId = Company, Status = CompanyStatus.ACTIVE }, Member, Term,
                new MembershipPackageVersion { PackageVersionId = Term.PackageVersionId, Name = "Gói đang dùng" }]);
            Billing.Invoice = new(Term.BillingInvoiceId.Value, Tenant, "MEMBERSHIP_FEE", Term.SubscriptionId,
                "COMPANY", Company, "TENANT", Tenant, null, "PAID");
        }
        public Task<AiAssistantAccountSnapshot> Read() => Reader.ReadAsync(Tenant, Actor, new(Company), default);
    }

    [Fact]
    public async Task FreshOwnerSnapshot_UsesBillingReadAndDoesNotExposeOtherCompanies()
    {
        var f = new Fixture();
        var other = new Membership { MembershipId = Guid.NewGuid(), CompanyId = Guid.NewGuid(), TenantId = f.Tenant, Status = MembershipStatus.ACTIVE };
        f.Store.Rows.AddRange([other, new MembershipPackageSubscription { MembershipId = other.MembershipId,
            SubscriptionId = Guid.NewGuid(), CreatedAt = f.Clock.GetUtcNow().AddDays(1), Status = PackageSubscriptionStatus.PENDING }]);
        var result = await f.Read();
        Assert.Equal(f.Company, result.CompanyId); Assert.Equal(f.Actor.ToString("D"), result.ExternalActorId);
        Assert.Equal(f.Tenant, result.TenantId); Assert.Equal("PAID", result.MembershipFeeStatus);
        Assert.Equal("Gói đang dùng", result.PackageName); Assert.Equal(1, f.Billing.Reads);
    }

    [Theory]
    [InlineData("company")][InlineData("tenant")][InlineData("invoice")][InlineData("source")]
    public async Task ForeignBillingReferencesNeverBecomeOwnerFacts(string field)
    {
        var f = new Fixture(); var original = f.Billing.Invoice!;
        f.Billing.Invoice = field switch {
            "company" => original with { PayerId = Guid.NewGuid() },
            "tenant" => original with { TenantId = Guid.NewGuid() },
            "invoice" => original with { InvoiceId = Guid.NewGuid() },
            _ => original with { SourceId = Guid.NewGuid() }
        };
        Assert.Null((await f.Read()).MembershipFeeStatus);
    }

    [Fact]
    public async Task BillingFailureIsUnknown_EvenWhenCompanyProjectionSaysPaid()
    {
        var f = new Fixture(); f.Billing.Fail = true;
        Assert.Null((await f.Read()).MembershipFeeStatus);
        Assert.Equal(PackageSubscriptionStatus.PAID, f.Term.Status);
    }

    [Fact]
    public async Task LatestUnpaidRenewalDoesNotOverwriteCurrentPackageName()
    {
        var f = new Fixture();
        var pending = new MembershipPackageSubscription { MembershipId = f.Member.MembershipId, SubscriptionId = Guid.NewGuid(),
            BillingInvoiceId = Guid.NewGuid(), PackageVersionId = Guid.NewGuid(), Status = PackageSubscriptionStatus.PENDING, CreatedAt = f.Clock.GetUtcNow() };
        f.Store.Rows.Add(pending);
        f.Billing.Invoice = new(pending.BillingInvoiceId.Value, f.Tenant, "MEMBERSHIP_FEE", pending.SubscriptionId,
            "COMPANY", f.Company, "TENANT", f.Tenant, null, "ISSUED");
        var result = await f.Read();
        Assert.Equal("Gói đang dùng", result.PackageName); Assert.Equal("ISSUED", result.MembershipFeeStatus);
    }

    [Fact]
    public async Task WrongCompanyOrExpiredMembershipDeniedBeforeBillingRead()
    {
        var f = new Fixture();
        await Assert.ThrowsAsync<BusinessException>(() => f.Reader.ReadAsync(f.Tenant, f.Actor, new(Guid.NewGuid()), default));
        f.Member.EndsAt = f.Clock.GetUtcNow();
        await Assert.ThrowsAsync<BusinessException>(f.Read);
        Assert.Equal(0, f.Billing.Reads);
    }

    [Fact]
    public async Task CurrentPackageExpiry_IsNotReplacedByLongerMembershipOrFutureRenewal()
    {
        var f = new Fixture();
        f.Member.EndsAt = f.Clock.GetUtcNow().AddYears(2);
        f.Store.Rows.Add(new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(),
            MembershipId = f.Member.MembershipId, PackageVersionId = Guid.NewGuid(), Status = PackageSubscriptionStatus.PAID,
            StartsAt = f.Term.EndsAt, EndsAt = f.Member.EndsAt, CreatedAt = f.Clock.GetUtcNow() });
        var result = await f.Read();
        Assert.Equal(f.Term.EndsAt, result.PackageEndsAt);
        Assert.Equal(f.Member.EndsAt, result.MembershipEndsAt);
        Assert.NotEqual(result.PackageEndsAt, result.MembershipEndsAt);
    }

    [Fact]
    public async Task MissingActivePackage_DoesNotInferItsExpiryFromMembership()
    {
        var f = new Fixture();
        f.Member.EndsAt = f.Clock.GetUtcNow().AddYears(1);
        f.Term.Status = PackageSubscriptionStatus.PENDING;
        var result = await f.Read();
        Assert.Null(result.PackageName);
        Assert.Null(result.PackageEndsAt);
        Assert.Equal(f.Member.EndsAt, result.MembershipEndsAt);
    }
    [Fact] public async Task AvailablePackagesUseOnlyActiveCurrentTenantAndEffectiveQuestionLimit()
    {
        var f=new Fixture();
        foreach (var (tenant,status,name) in new[] {
            (f.Tenant,ActiveStatus.ACTIVE,"Đang bán"), (f.Tenant,ActiveStatus.INACTIVE,"Ngừng bán"),
            (Guid.NewGuid(),ActiveStatus.ACTIVE,"Hiệp hội khác") })
        {
            var id=Guid.NewGuid(); var version=Guid.NewGuid();
            f.Store.Rows.AddRange([new MembershipPackage { PackageId=id,TenantId=tenant,Name=name,Status=status,CurrentVersionId=version },
                new MembershipPackageVersion { PackageVersionId=version,PackageId=id,Name=name,Price=120000,BillingCycle="MONTHLY",AiQuestionsPerMonth=20 }]);
        }
        var result=await f.Read(); var offer=Assert.Single(result.Packages!);
        Assert.Equal("Đang bán",offer.Name); Assert.Equal(120000,offer.Price); Assert.Equal("MONTHLY",offer.BillingCycle);
        Assert.Equal(10,Assert.Single(offer.Benefits,x=>x.Code==PackageAllowances.AiQuestions).Limit);
    }

}
