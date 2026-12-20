using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusReconcilePurchase;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipBilling.Commands.BillingStatusReconcilePurchase;

/// <summary>
/// Reconciliation applies the current billing invoice state to the purchase. Only a paid invoice activates the membership.
/// </summary>
[Trait("Scope", "Core")]
public sealed class BillingStatusReconcilePurchaseCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestClock _clock = new();
    private readonly FakeBilling _billing = new();
    private FakeMemberships Members() => new(_store);
    private BillingInvoiceStatusHandlerActions BillingActions() => new(_store, _clock, _billing, Members());
    private Membership PendingMember()
    {
        TestData.ApprovedBusiness(_store); TestData.Package(_store);
        return _store.Seed(new Membership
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
    private MembershipPackageVersion Offer => _store.Rows<MembershipPackageVersion>().OrderByDescending(v => v.Version).First();
    private MembershipPackageSubscription PendingPurchase(bool invoiced = true)
    {
        var member = PendingMember();
        var term = _store.Seed(new MembershipPackageSubscription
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
        _billing.Invoices[term.SubscriptionId] = new(term.BillingInvoiceId.Value, TestData.TenantId, "MEMBERSHIP_FEE", term.SubscriptionId, "COMPANY", TestData.CompanyId, "TENANT", TestData.TenantId, term.DueAt, status);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task AppliesCurrentPaidInvoiceThroughReconciliation()
    {
        var term = PendingPurchase();
        Invoice(term, "PAID");

        await new BillingStatusReconcilePurchaseCommandHandler(BillingActions()).Handle(new(term.SubscriptionId), default);

        Assert.Equal(MembershipStatus.ACTIVE, _store.Rows<Membership>().Single().Status);
        Assert.Equal(PackageSubscriptionStatus.PAID, _store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Single(_store.Rows<OutboxMessage>());
        Assert.Equal(1, _store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task UnpaidIssuedInvoiceLeavesPurchasePending()
    {
        var term = PendingPurchase();
        await new BillingStatusReconcilePurchaseCommandHandler(BillingActions()).Handle(new(term.SubscriptionId), default);
        Assert.Equal(PackageSubscriptionStatus.PENDING, _store.Rows<MembershipPackageSubscription>().Single().Status);
    }
}
