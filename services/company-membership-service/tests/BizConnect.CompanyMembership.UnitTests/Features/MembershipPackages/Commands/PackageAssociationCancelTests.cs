using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageAssociationCancel;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands;

// FN-028-03 Retry invoice generation or cancel unpaid purchase
public sealed class PackageAssociationCancelTests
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

    private Task<PackageSubscriptionView> Cancel(MembershipPackageSubscription term) =>
        new PackageAssociationCancelCommandHandler(_w.Actions(), _w.Store, _w.Actor).Handle(new(TestData.TenantId, term.MembershipId, term.SubscriptionId), default);

    [Fact, UnitCase("FN-028-03", "UTCID01", "N", Pre = "Unpaid purchase", Input = "AA cancels the purchase",
        Return = "Invoice VOID in billing; purchase VOID; owner notified", Exception = "None")]
    public async Task FN028_03_UTCID01_VoidsUnpaidPurchaseAfterBillingConfirms()
    {
        var term = PendingPurchase();

        var result = await Cancel(term);

        Assert.Equal(PackageSubscriptionStatus.VOID, result.Subscription.Status);
        Assert.Null(_w.Store.Rows<Membership>().Single().BillingInvoiceId);
        Assert.Equal("VOID", _w.Billing.Invoices[term.SubscriptionId].Status);
        Assert.Single(_w.Billing.Cancellations);
        Assert.Equal(1, _w.Store.Saves);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }

    [Fact, UnitCase("FN-028-03", "UTCID04", "A", Pre = "Billing already collected the payment", Input = "AA cancels the purchase",
        Return = "Purchase stays PENDING; nothing saved", Exception = "BusinessException 409 PACKAGE_PAYMENT_ALREADY_COLLECTED")]
    public async Task FN028_03_UTCID04_CollectedPaymentCannotBeCancelledLocally()
    {
        var term = PendingPurchase();
        _w.Billing.Invoices[term.SubscriptionId] = _w.Billing.Invoices[term.SubscriptionId] with
        {
            Status = "PAID"
        };

        await Expect.Failure(() => Cancel(term), "PACKAGE_PAYMENT_ALREADY_COLLECTED");
        Assert.Equal(PackageSubscriptionStatus.PENDING, _w.Store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Empty(_w.Store.Rows<MembershipHistory>());
        Assert.Equal(0, _w.Store.Saves);
    }
}
