using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRetry;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands;

// FN-028-03 Retry invoice generation or cancel unpaid purchase
public sealed class PackageRetryTests
{
    private readonly MembershipPurchaseWorld _w = new();
    private Membership PendingMember()
    {
        TestData.ApprovedBusiness(_w.Store); TestData.Package(_w.Store);
        return _w.Store.Seed(new Membership { MembershipId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,SourceType=MembershipSourceType.ADMIN_IMPORT,Status=MembershipStatus.PENDING_FEE,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=1 });
    }
    private MembershipPackageVersion Offer => _w.Store.Rows<MembershipPackageVersion>().OrderByDescending(v=>v.Version).First();
    private MembershipPackageSubscription PendingPurchase(bool invoiced=true)
    {
        var member=PendingMember();
        var term=_w.Store.Seed(new MembershipPackageSubscription { SubscriptionId=Guid.NewGuid(),MembershipId=member.MembershipId,PackageVersionId=Offer.PackageVersionId,ClientRequestId=Guid.NewGuid(),Status=PackageSubscriptionStatus.PENDING,DueAt=TestData.Now.AddDays(1),CreatedAt=TestData.Now,Operation=MembershipPackageOperation.PURCHASE,PurchaseKind=PackagePurchaseKind.NEW_PURCHASE });
        if(invoiced) { term.BillingInvoiceId=Guid.NewGuid(); member.BillingInvoiceId=term.BillingInvoiceId; member.PackageId=Offer.PackageId; Invoice(term,"ISSUED"); }
        return term;
    }
    private void Invoice(MembershipPackageSubscription term,string status)
    {
        term.BillingInvoiceId ??=Guid.NewGuid();
        _w.Billing.Invoices[term.SubscriptionId]=new(term.BillingInvoiceId.Value,TestData.TenantId,"MEMBERSHIP_FEE",term.SubscriptionId,"COMPANY",TestData.CompanyId,"TENANT",TestData.TenantId,term.DueAt,status);
    }

    [Fact, UnitCase("FN-028-03", "UTCID07", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN028_03_UTCID07_ProvisionsRetainedIntentFromSavedPrice()
    {
        var term = PendingPurchase(invoiced: false);
        var member = _w.Store.Rows<Membership>().Single();

        var result = await new PackageRetryCommandHandler(_w.Actions(), _w.Store).Handle(new(TestData.CompanyId, member.MembershipId, term.SubscriptionId), default);

        Assert.Equal("PROVISIONED", result.InvoiceProvisioningStatus);
        Assert.NotNull(_w.Store.Rows<MembershipPackageSubscription>().Single().BillingInvoiceId);
        Assert.Equal(100_000, Assert.Single(_w.Billing.Creates).Amount);
        Assert.Single(_w.Store.Rows<MembershipPackageSubscription>());
    }

    [Fact, UnitCase("FN-028-03", "UTCID08", "A", Pre = "Billing responds with another tenant", Input = "Valid request",
        Return = "No invoice correlation accepted", Exception = "None")]
    public async Task FN028_03_UTCID08_MismatchedInvoiceDoesNotAttachToPurchase()
    {
        var term = PendingPurchase(invoiced: false);
        var member = _w.Store.Rows<Membership>().Single();
        _w.Billing.CreateResult = new(Guid.NewGuid(), Guid.NewGuid(), "MEMBERSHIP_FEE", term.SubscriptionId, "COMPANY", TestData.CompanyId, "TENANT", TestData.TenantId, term.DueAt, "ISSUED");

        var result = await new PackageRetryCommandHandler(_w.Actions(), _w.Store).Handle(new(TestData.CompanyId, member.MembershipId, term.SubscriptionId), default);

        Assert.Equal("BILLING_CORRELATION_CONFLICT", result.InvoiceProvisioningStatus);
        Assert.Null(_w.Store.Rows<MembershipPackageSubscription>().Single().BillingInvoiceId);
        Assert.Equal(0, _w.Store.Saves);
    }
}
