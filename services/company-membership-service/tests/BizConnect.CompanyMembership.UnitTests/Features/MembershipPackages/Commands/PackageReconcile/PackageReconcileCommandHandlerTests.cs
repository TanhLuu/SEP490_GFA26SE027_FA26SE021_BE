using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageReconcile;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands.PackageReconcile;

/// <summary>
/// Reconciliation applies the current billing invoice state to the purchase. Only a paid invoice activates the membership and another company cannot reconcile.
/// </summary>
[Trait("Scope", "Core")]
public sealed class PackageReconcileCommandHandlerTests
{
    private readonly MembershipPurchaseWorld _w = new();
    private BillingInvoiceStatusHandlerActions BillingActions() => new(_w.Store, _w.Clock, _w.Billing, _w.Members());
    private Membership PendingMember()
    {
        TestData.ApprovedBusiness(_w.Store); TestData.Package(_w.Store);
        return _w.Store.Seed(new Membership
        {
            MembershipId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            CompanyId = TestData.CompanyId,
            SourceType = MembershipSourceType.ADMIN_IMPORT,
            Status = MembershipStatus.PENDING_FEE,
            CreatedAt = TestData.Now.AddDays(-1),
            UpdatedAt = TestData.Now.AddDays(-1),
            Version = 1
        });
    }
    private MembershipPackageVersion Offer => _w.Store.Rows<MembershipPackageVersion>().OrderByDescending(v => v.Version).First();
    private MembershipPackageSubscription PendingPurchase(bool invoiced = true)
    {
        var member = PendingMember();
        var term = _w.Store.Seed(new MembershipPackageSubscription
        {
            SubscriptionId = Guid.NewGuid(),
            MembershipId = member.MembershipId,
            PackageVersionId = Offer.PackageVersionId,
            ClientRequestId = Guid.NewGuid(),
            Status = PackageSubscriptionStatus.PENDING,
            DueAt = TestData.Now.AddDays(1),
            CreatedAt = TestData.Now,
            Operation = MembershipPackageOperation.PURCHASE,
            PurchaseKind = PackagePurchaseKind.NEW_PURCHASE
        });
        if (invoiced) { term.BillingInvoiceId = Guid.NewGuid(); member.BillingInvoiceId = term.BillingInvoiceId; member.PackageId = Offer.PackageId; Invoice(term, "ISSUED"); }
        return term;
    }
    private void Invoice(MembershipPackageSubscription term, string status)
    {
        term.BillingInvoiceId ??= Guid.NewGuid();
        _w.Billing.Invoices[term.SubscriptionId] = new(term.BillingInvoiceId.Value, TestData.TenantId, "MEMBERSHIP_FEE", term.SubscriptionId, "COMPANY", TestData.CompanyId, "TENANT", TestData.TenantId, term.DueAt, status);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task VerifiedBillingPaymentActivatesPendingPurchase()
    {
        var term = PendingPurchase();
        _w.Billing.Invoices[term.SubscriptionId] = _w.Billing.Invoices[term.SubscriptionId] with
        {
            Status = "PAID"
        };

        var result = await new PackageReconcileCommandHandler(BillingActions(), _w.Actions(), _w.Store).Handle(new(TestData.CompanyId, term.MembershipId, term.SubscriptionId), default);

        Assert.Equal(PackageSubscriptionStatus.PAID, result.Subscription.Status);
        Assert.Equal(MembershipStatus.ACTIVE, _w.Store.Rows<Membership>().Single().Status);
        Assert.Equal(TestData.Now, _w.Store.Rows<Membership>().Single().ActivatedAt);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OtherCompanyCannotReconcilePayment()
    {
        var term = PendingPurchase();
        _w.Actor.Company = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<BusinessException>(() => new PackageReconcileCommandHandler(BillingActions(), _w.Actions(), _w.Store).Handle(new(TestData.CompanyId, term.MembershipId, term.SubscriptionId), default));

        Assert.Equal(403, error.Status);
        Assert.Empty(_w.Billing.Reads);
        Assert.Equal(0, _w.Store.Saves);
    }
}
