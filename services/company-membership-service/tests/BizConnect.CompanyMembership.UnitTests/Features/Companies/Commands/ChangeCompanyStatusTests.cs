using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.ChangeCompanyStatus;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Commands;

// FN-021-02 Suspend or restore a company
public sealed class ChangeCompanyStatusTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakeBilling _billing=new();
    private FakeMemberships Members() => new(_store);
    private BillingInvoiceStatusHandlerActions BillingActions() => new(_store,_clock,_billing,Members());
    private Membership PendingMember()
    {
        TestData.ApprovedBusiness(_store); TestData.Package(_store);
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,SourceType=MembershipSourceType.ADMIN_IMPORT,Status=MembershipStatus.PENDING_FEE,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=1 });
    }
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

    private Task<CompanyView> Change(bool restore = false, long version = 3) =>
        new ChangeCompanyStatusCommandHandler(new CompanySuspensionActions(BillingActions(), _store, _actor, _clock)).Handle(new(TestData.CompanyId, restore, new() { Version = version, Reason = "Administrative legal review" }), default);

    [Fact, UnitCase("FN-021-02", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN021_02_UTCID01_SuspendsVerifiedCompanyAndNotifiesOwners()
    {
        _store.Seed(TestData.Company());

        var result = await Change();

        Assert.Equal((CompanyStatus.SUSPENDED, 4L), (result.Status, result.Version));
        Assert.Equal("Administrative legal review", result.StatusReason);
        Assert.Equal(MembershipNotifications.CompanyStatusChanged, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-021-02", "UTCID02", "N", Pre = "Suspended company with collected pending membership payment", Input = "Restore company",
        Return = "Company restored and deferred membership activated", Exception = "None")]
    public async Task FN021_02_UTCID02_RestoreAppliesDeferredPaidMembership()
    {
        var term = PendingPurchase();
        _store.Rows<Company>().Single().Status = CompanyStatus.SUSPENDED;
        Invoice(term, "PAID");

        var result = await Change(restore: true);

        Assert.Equal(CompanyStatus.ACTIVE, result.Status);
        Assert.Equal(MembershipStatus.ACTIVE, _store.Rows<Membership>().Single().Status);
        Assert.Equal(PackageSubscriptionStatus.PAID, _store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Equal(2, _store.Rows<OutboxMessage>().Count());
    }

    [Fact, UnitCase("FN-021-02", "UTCID03", "A", Pre = "Caller not Super Admin", Input = "Valid request",
        Return = "No status change or read", Exception = "BusinessException:403")]
    public async Task FN021_02_UTCID03_NonAdminCannotChangeCompanyStatus()
    {
        _store.Seed(TestData.Company());
        _actor.SuperAdmin = false;

        var error = await Assert.ThrowsAsync<BusinessException>(() => Change());

        Assert.Equal(403, error.Status);
        Assert.Empty(_store.Rows<OutboxMessage>());
        Assert.Equal(0, _store.Reads);
    }

    [Fact, UnitCase("FN-021-02", "UTCID04", "A", Pre = "Valid stored state", Input = "Company version 2; stored version 3",
        Return = "No status change", Exception = "BusinessException:409")]
    public async Task FN021_02_UTCID04_StaleAdministrativeVersionCannotSuspend()
    {
        _store.Seed(TestData.Company());

        await Expect.Failure(() => Change(version: 2), "CONCURRENCY_CONFLICT");
        Assert.Equal(CompanyStatus.ACTIVE, _store.Rows<Company>().Single().Status);
        Assert.Equal(0, _store.Saves);
    }
}
