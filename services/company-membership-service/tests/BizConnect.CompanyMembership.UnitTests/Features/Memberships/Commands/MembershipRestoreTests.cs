using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Commands;

// FN-030-02 Suspend, restore or terminate a member (AA)
public sealed class MembershipRestoreTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakeBilling _billing=new();
    private readonly FakePlatformQuota _quota=new();
    private FakeMemberships Members() => new(_store);
    private MembershipQuotaGuardActions Guard() => new(_store,_quota,_store);
    private BillingInvoiceStatusHandlerActions BillingActions() => new(_store,_clock,_billing,Members());
    private Membership PendingMember()
    {
        TestData.ApprovedBusiness(_store); TestData.Package(_store);
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,SourceType=MembershipSourceType.ADMIN_IMPORT,Status=MembershipStatus.PENDING_FEE,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=1 });
    }
    private Membership ActiveMember() { TestData.ApprovedBusiness(_store); return TestData.Member(_store); }
    private MembershipPackageVersion Offer => _store.Rows<MembershipPackageVersion>().OrderByDescending(v=>v.Version).First();
    private MembershipPackageSubscription PendingPurchase(bool invoiced=true)
    {
        var member=PendingMember();
        var term=_store.Seed(new MembershipPackageSubscription { SubscriptionId=Guid.NewGuid(),MembershipId=member.MembershipId,PackageVersionId=Offer.PackageVersionId,ClientRequestId=Guid.NewGuid(),Status=PackageSubscriptionStatus.PENDING,DueAt=TestData.Now.AddDays(1),CreatedAt=TestData.Now,Operation=MembershipPackageOperation.PURCHASE,PurchaseKind=PackagePurchaseKind.NEW_PURCHASE });
        if(invoiced) { term.BillingInvoiceId=Guid.NewGuid(); member.BillingInvoiceId=term.BillingInvoiceId; member.PackageId=Offer.PackageId; Invoice(term,"ISSUED"); }
        return term;
    }
    private void Invoice(MembershipPackageSubscription term,string status)
    {
        term.BillingInvoiceId ??=Guid.NewGuid();
        _billing.Invoices[term.SubscriptionId]=new(term.BillingInvoiceId.Value,TestData.TenantId,"MEMBERSHIP_FEE",term.SubscriptionId,"COMPANY",TestData.CompanyId,"TENANT",TestData.TenantId,term.DueAt,status);
    }
    private MembershipDisplayReaderActions Display() => new(_store,_clock);
    private MembershipLifecycleActions Lifecycle() => new(_store,_actor,_clock,_store,Members(),Display());

    private Task<MembershipView> Restore(Membership row, long? version = null) =>
        new MembershipRestoreCommandHandler(Guard(), BillingActions(), Lifecycle(), _store, _actor, _clock).Handle(new(TestData.TenantId, row.MembershipId, new() { Version = version ?? row.Version }), default);

    [Fact, UnitCase("FN-030-02", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_02_UTCID03_RestoresUnexpiredPaidMembership()
    {
        var row = ActiveMember();
        row.Status = MembershipStatus.SUSPENDED;

        var result = await Restore(row);

        Assert.Equal(MembershipStatus.ACTIVE, result.Status);
        Assert.Equal("RESTORED", Assert.Single(_store.Rows<MembershipHistory>()).EventType);
        Assert.Single(_store.Rows<OutboxMessage>());
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-030-02", "UTCID04", "N", Pre = "Suspended paid period already ended", Input = "Restore membership",
        Return = "EXPIRED state permits purchase without active benefits", Exception = "None")]
    public async Task FN030_02_UTCID04_ExpiredRestoreDoesNotGrantUnpaidAccess()
    {
        var row = ActiveMember();
        row.Status = MembershipStatus.SUSPENDED;
        _clock.Now = row.EndsAt!.Value.AddDays(1);

        var result = await Restore(row);

        Assert.Equal(MembershipStatus.EXPIRED, result.Status);
        Assert.Empty(_quota.Calls);
    }

    [Fact, UnitCase("FN-030-02", "UTCID05", "B", Pre = "SaaS active-member quota is zero", Input = "Valid request",
        Return = "Suspension retained", Exception = "BusinessException:409")]
    public async Task FN030_02_UTCID05_QuotaMustBeAvailableBeforeRestoringActiveAccess()
    {
        var row = ActiveMember();
        row.Status = MembershipStatus.SUSPENDED;
        _quota.Members = 0;

        await Expect.Failure(() => Restore(row), "MEMBERSHIP_QUOTA_EXCEEDED");
        Assert.Equal(MembershipStatus.SUSPENDED, _store.Rows<Membership>().Single().Status);
        Assert.Empty(_store.Rows<OutboxMessage>());
        Assert.Equal(0, _store.Saves);
    }
}
