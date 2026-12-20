using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageExpireOverdue;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands.PackageExpireOverdue;

/// <summary>
/// An overdue unpaid purchase is voided once after billing cancels the invoice. A purchase already collected is left untouched.
/// </summary>
[Trait("Scope", "Core")]
public sealed class PackageExpireOverdueCommandHandlerTests
{
    private readonly MembershipPurchaseWorld _w = new();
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

    private Task<bool> Expire(MembershipPackageSubscription term) =>
        new PackageExpireOverdueCommandHandler(_w.Actions(), _w.Store, _w.Clock, _w.Billing, _w.Members()).Handle(new(term.SubscriptionId), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ExpiresOverdueUnpaidPurchaseIdempotently()
    {
        var term = PendingPurchase();
        _w.Clock.Now = TestData.Now.AddDays(2);

        Assert.True(await Expire(term));
        Assert.False(await Expire(term));
        Assert.Equal(PackageSubscriptionStatus.VOID, _w.Store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Single(_w.Billing.Cancellations);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task PurchaseBeforeDueDateIsNotExpired()
    {
        var term = PendingPurchase();

        var result = await Expire(term);

        Assert.False(result);
        Assert.Equal(PackageSubscriptionStatus.PENDING, _w.Store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Empty(_w.Billing.Cancellations);
        Assert.Equal(0, _w.Store.Saves);
    }
}
