using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Commands.LeaveCompanyMembership;

/// <summary>
/// Leaving ends the membership while keeping historical paid periods. An open purchase must be cancelled explicitly before leaving.
/// </summary>
[Trait("Scope", "Core")]
public sealed class LeaveCompanyMembershipCommandHandlerTests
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
    private Membership ActiveMember() { TestData.ApprovedBusiness(_w.Store); return TestData.Member(_w.Store); }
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
    private MembershipDisplayReaderActions Display() => new(_w.Store, _w.Clock);
    private MembershipLifecycleActions Lifecycle() => new(_w.Store, _w.Actor, _w.Clock, _w.Store, _w.Members(), Display());

    private Task<MembershipView> Leave(Membership row, bool cancel = false) =>
        new LeaveCompanyMembershipCommandHandler(_w.Actions(), Lifecycle(), Display(), _w.Actor, _w.Store).Handle(new(TestData.CompanyId, row.MembershipId, new() { Version = row.Version, CancelPendingPurchase = cancel }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerLeavesWithoutChangingHistoricalPaidPeriod()
    {
        var row = ActiveMember();
        var paid = _w.Store.Rows<MembershipPackageSubscription>().Single();
        var end = paid.EndsAt;

        var result = await Leave(row);

        Assert.Equal(MembershipStatus.CANCELLED, result.Status);
        Assert.Equal("LEFT", Assert.Single(_w.Store.Rows<MembershipHistory>()).EventType);
        Assert.Equal(TestData.Now, paid.ReplacedAt);
        Assert.Equal(PackageSubscriptionStatus.PAID, paid.Status);
        Assert.Equal(end, _w.Store.Rows<MembershipPackageSubscription>().Single().EndsAt);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OpenPaymentMustBeCancelledExplicitly()
    {
        PendingPurchase();
        var row = _w.Store.Rows<Membership>().Single();

        await Expect.Failure(() => Leave(row), "MEMBERSHIP_PAYMENT_IN_PROGRESS");
        Assert.Equal(MembershipStatus.PENDING_FEE, _w.Store.Rows<Membership>().Single().Status);
        Assert.Empty(_w.Billing.Cancellations);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerMayLeaveByCancellingThePendingPurchase()
    {
        var term = PendingPurchase();
        var row = _w.Store.Rows<Membership>().Single();

        var result = await Leave(row, cancel: true);

        Assert.Equal(MembershipStatus.CANCELLED, result.Status);
        Assert.Equal(PackageSubscriptionStatus.VOID, _w.Store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Equal(term.SubscriptionId, Assert.Single(_w.Billing.Cancellations).Source);
        Assert.Contains(_w.Store.Rows<MembershipHistory>(), h => h.EventType == "LEFT");
    }
}
