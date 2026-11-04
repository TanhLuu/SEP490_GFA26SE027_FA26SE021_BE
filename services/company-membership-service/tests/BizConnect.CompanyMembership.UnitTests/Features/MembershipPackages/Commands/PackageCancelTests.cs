using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageCancel;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands;

// FN-028-03 Retry invoice generation or cancel unpaid purchase
public sealed class PackageCancelTests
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
        new PackageCancelCommandHandler(_w.Actions()).Handle(new(TestData.CompanyId, term.MembershipId, term.SubscriptionId), default);

    [Fact, UnitCase("FN-028-03", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN028_03_UTCID03_VoidsUnpaidPurchaseAfterBillingConfirms()
    {
        var term = PendingPurchase();

        var result = await Cancel(term);

        Assert.Equal(PackageSubscriptionStatus.VOID, result.Subscription.Status);
        Assert.Null(_w.Store.Rows<Membership>().Single().BillingInvoiceId);
        Assert.Equal("VOID", _w.Billing.Invoices[term.SubscriptionId].Status);
        Assert.Single(_w.Billing.Cancellations);
        Assert.Equal(1, _w.Store.Saves);
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
    }

    [Fact, UnitCase("FN-028-03", "UTCID04", "A", Pre = "Billing has collected payment", Input = "Valid request",
        Return = "No local cancellation", Exception = "BusinessException:409")]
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

    [Fact, UnitCase("FN-028-03", "UTCID09", "A", Pre = "Purchase already PAID", Input = "Buyer cancels",
        Return = "Purchase kept; billing not called", Exception = "BusinessException:409 PACKAGE_PURCHASE_NOT_PENDING")]
    public async Task FN028_03_UTCID09_PaidPurchaseCannotBeCancelled()
    {
        var term = PendingPurchase();
        term.Status = PackageSubscriptionStatus.PAID;

        await Expect.Failure(() => Cancel(term), "PACKAGE_PURCHASE_NOT_PENDING", 409);
        Assert.Equal("ISSUED", _w.Billing.Invoices[term.SubscriptionId].Status);
    }

    [Fact, UnitCase("FN-028-03", "UTCID10", "A", Pre = "Caller owns a different company", Input = "Cancel this company's purchase",
        Return = "Purchase kept", Exception = "BusinessException:403 COMPANY_OWNER_REQUIRED")]
    public async Task FN028_03_UTCID10_OnlyBuyerOwnerCancels()
    {
        var term = PendingPurchase();
        _w.Actor.Company = Guid.NewGuid();

        await Expect.Failure(() => Cancel(term), "COMPANY_OWNER_REQUIRED", 403);
        Assert.Equal(PackageSubscriptionStatus.PENDING, term.Status);
    }

    [Fact, UnitCase("FN-028-03", "UTCID11", "A", Pre = "Membership has one pending purchase", Input = "Unknown subscription id",
        Return = "Nothing cancelled", Exception = "BusinessException:404 PACKAGE_SUBSCRIPTION_NOT_FOUND")]
    public async Task FN028_03_UTCID11_UnknownPurchaseIsNotFound()
    {
        var term = PendingPurchase();

        await Expect.Failure(() => new PackageCancelCommandHandler(_w.Actions()).Handle(new(TestData.CompanyId, term.MembershipId, Guid.NewGuid()), default), "PACKAGE_SUBSCRIPTION_NOT_FOUND", 404);
        Assert.Equal(PackageSubscriptionStatus.PENDING, term.Status);
    }
}
