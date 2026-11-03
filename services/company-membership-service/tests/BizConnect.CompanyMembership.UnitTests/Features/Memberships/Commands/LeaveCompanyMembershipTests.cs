using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Commands;

// FN-030-03 View membership status, leave or rejoin (Business)
public sealed class LeaveCompanyMembershipTests
{
    private readonly MembershipPurchaseWorld _w = new();
    private Membership PendingMember()
    {
        TestData.ApprovedBusiness(_w.Store); TestData.Package(_w.Store);
        return _w.Store.Seed(new Membership { MembershipId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,SourceType=MembershipSourceType.ADMIN_IMPORT,Status=MembershipStatus.PENDING_FEE,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=1 });
    }
    private Membership ActiveMember() { TestData.ApprovedBusiness(_w.Store); return TestData.Member(_w.Store); }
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
    private MembershipDisplayReaderActions Display() => new(_w.Store,_w.Clock);
    private MembershipLifecycleActions Lifecycle() => new(_w.Store,_w.Actor,_w.Clock,_w.Store,_w.Members(),Display());

    private Task<MembershipView> Leave(Membership row, bool cancel = false) =>
        new LeaveCompanyMembershipCommandHandler(_w.Actions(), Lifecycle(), Display(), _w.Actor, _w.Store).Handle(new(TestData.CompanyId, row.MembershipId, new() { Version = row.Version, CancelPendingPurchase = cancel }), default);

    [Fact, UnitCase("FN-030-03", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_03_UTCID01_OwnerLeavesWithoutChangingHistoricalPaidPeriod()
    {
        var row = ActiveMember();
        var paid = _w.Store.Rows<MembershipPackageSubscription>().Single();
        var end = paid.EndsAt;

        var result = await Leave(row);

        Assert.Equal(MembershipStatus.CANCELLED, result.Status);
        Assert.Equal("LEFT", Assert.Single(_w.Store.Rows<MembershipHistory>()).EventType);
        Assert.Equal(end, _w.Store.Rows<MembershipPackageSubscription>().Single().EndsAt);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }

    [Fact, UnitCase("FN-030-03", "UTCID02", "A", Pre = "Unpaid purchase pending", Input = "Leave without cancellation consent",
        Return = "No departure or billing cancellation", Exception = "BusinessException:409")]
    public async Task FN030_03_UTCID02_OpenPaymentMustBeCancelledExplicitly()
    {
        PendingPurchase();
        var row = _w.Store.Rows<Membership>().Single();

        await Expect.Failure(() => Leave(row), "MEMBERSHIP_PAYMENT_IN_PROGRESS");
        Assert.Equal(MembershipStatus.PENDING_FEE, _w.Store.Rows<Membership>().Single().Status);
        Assert.Empty(_w.Billing.Cancellations);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-030-03", "UTCID03", "N", Pre = "Unpaid purchase pending", Input = "Leave and cancel purchase",
        Return = "Void invoice then leave using refreshed version", Exception = "None")]
    public async Task FN030_03_UTCID03_ExplicitConsentCancelsPurchaseBeforeLeaving()
    {
        PendingPurchase();
        var row = _w.Store.Rows<Membership>().Single();

        var result = await Leave(row, cancel: true);

        Assert.Equal(MembershipStatus.CANCELLED, result.Status);
        Assert.Equal(PackageSubscriptionStatus.VOID, _w.Store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Single(_w.Billing.Cancellations);
        Assert.Contains(_w.Store.Rows<MembershipHistory>(), h => h.EventType == "LEFT");
        Assert.Equal(2, _w.Store.Saves);
    }
}
