using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Commands;

// FN-030-02 Suspend, restore or terminate a member (AA)
public sealed class TransitionMembershipTests
{
    private readonly MembershipPurchaseWorld _w = new();
    private MembershipPackageVersion Offer => _w.Store.Rows<MembershipPackageVersion>().OrderByDescending(v=>v.Version).First();
    private Membership PendingMember()
    {
        TestData.ApprovedBusiness(_w.Store); TestData.Package(_w.Store);
        return _w.Store.Seed(new Membership { MembershipId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,SourceType=MembershipSourceType.ADMIN_IMPORT,Status=MembershipStatus.PENDING_FEE,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=1 });
    }
    private MembershipPackageSubscription PendingPurchase(Membership member)
    {
        var term=_w.Store.Seed(new MembershipPackageSubscription { SubscriptionId=Guid.NewGuid(),MembershipId=member.MembershipId,PackageVersionId=Offer.PackageVersionId,ClientRequestId=Guid.NewGuid(),Status=PackageSubscriptionStatus.PENDING,DueAt=TestData.Now.AddDays(1),CreatedAt=TestData.Now,Operation=MembershipPackageOperation.PURCHASE,PurchaseKind=PackagePurchaseKind.NEW_PURCHASE,BillingInvoiceId=Guid.NewGuid() });
        member.BillingInvoiceId=term.BillingInvoiceId; member.PackageId=Offer.PackageId;
        _w.Billing.Invoices[term.SubscriptionId]=new(term.BillingInvoiceId!.Value,TestData.TenantId,"MEMBERSHIP_FEE",term.SubscriptionId,"COMPANY",TestData.CompanyId,"TENANT",TestData.TenantId,term.DueAt,"ISSUED");
        return term;
    }
    private MembershipLifecycleActions Lifecycle() => new(_w.Store,_w.Actor,_w.Clock,_w.Store,_w.Members(),new MembershipDisplayReaderActions(_w.Store,_w.Clock));

    private Task<MembershipView> Terminate(Membership row, bool cancelPending) =>
        new TransitionMembershipCommandHandler(Lifecycle(), _w.Actions(), _w.Store, _w.Actor).Handle(
            new(TestData.TenantId, row.MembershipId, MembershipStatus.CANCELLED,
                new() { Version = row.Version, Reason = "Không còn đáp ứng điều lệ", CancelPendingPurchase = cancelPending }), default);

    [Fact, UnitCase("FN-030-02", "UTCID05", "A", Pre = "Unpaid purchase pending", Input = "Terminate without cancellation consent",
        Return = "No termination or billing cancellation", Exception = "BusinessException:409")]
    public async Task FN030_02_UTCID05_OpenPurchaseBlocksTerminationWithoutConsent()
    {
        var member = PendingMember();
        PendingPurchase(member);

        await Expect.Failure(() => Terminate(member, false), "MEMBERSHIP_PAYMENT_IN_PROGRESS");
        Assert.Equal(MembershipStatus.PENDING_FEE, _w.Store.Rows<Membership>().Single().Status);
        Assert.Empty(_w.Billing.Cancellations);
    }

    [Fact, UnitCase("FN-030-02", "UTCID06", "N", Pre = "Unpaid purchase pending", Input = "Terminate with cancelPendingPurchase",
        Return = "Invoice voided, purchase VOID, membership CANCELLED", Exception = "None")]
    public async Task FN030_02_UTCID06_TerminationVoidsUnpaidPurchaseFirst()
    {
        var member = PendingMember();
        var term = PendingPurchase(member);

        var result = await Terminate(member, true);

        Assert.Equal(MembershipStatus.CANCELLED, result.Status);
        Assert.Equal(PackageSubscriptionStatus.VOID, _w.Store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Equal(term.SubscriptionId, Assert.Single(_w.Billing.Cancellations).Source);
        Assert.Contains(_w.Store.Rows<MembershipHistory>(), h => h.EventType == "TERMINATED");
    }

    [Fact, UnitCase("FN-030-02", "UTCID07", "A", Pre = "Billing refuses: money already received", Input = "Terminate with cancelPendingPurchase",
        Return = "Membership unchanged", Exception = "BusinessException:409")]
    public async Task FN030_02_UTCID07_PaidInvoiceKeepsMembership()
    {
        var member = PendingMember();
        PendingPurchase(member);
        _w.Billing.CancelFailure = new BusinessException(409, "BILLING_INVOICE_ALREADY_PAID");

        await Expect.Failure(() => Terminate(member, true), "BILLING_INVOICE_ALREADY_PAID");
        Assert.Equal(MembershipStatus.PENDING_FEE, _w.Store.Rows<Membership>().Single().Status);
        Assert.Equal(PackageSubscriptionStatus.PENDING, _w.Store.Rows<MembershipPackageSubscription>().Single().Status);
    }
}
