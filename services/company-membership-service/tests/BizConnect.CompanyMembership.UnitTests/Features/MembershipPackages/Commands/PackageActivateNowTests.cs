using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageActivateNow;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands;

// FN-028-01 Purchase, renew, change package or apply a prepaid term
public sealed class PackageActivateNowTests
{
    private readonly MembershipPurchaseWorld _w = new();
    private Membership ActiveMember() { TestData.ApprovedBusiness(_w.Store); return TestData.Member(_w.Store); }
    private MembershipPackageVersion Offer => _w.Store.Rows<MembershipPackageVersion>().OrderByDescending(v=>v.Version).First();
    private void Invoice(MembershipPackageSubscription term,string status)
    {
        term.BillingInvoiceId ??=Guid.NewGuid();
        _w.Billing.Invoices[term.SubscriptionId]=new(term.BillingInvoiceId.Value,TestData.TenantId,"MEMBERSHIP_FEE",term.SubscriptionId,"COMPANY",TestData.CompanyId,"TENANT",TestData.TenantId,term.DueAt,status);
    }

    private Task<PackageSubscriptionView> Activate(MembershipPackageSubscription term, bool accept = true) =>
        new PackageActivateNowCommandHandler(_w.Actions(), _w.Store, _w.Clock, _w.Billing, _w.Tenants, _w.Members()).Handle(new(TestData.CompanyId, term.MembershipId, term.SubscriptionId, new(accept)), default);

    [Fact, UnitCase("FN-028-01", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN028_01_UTCID01_AppliesPrepaidTermAndPreservesOriginalPaidDates()
    {
        var member = ActiveMember();
        var old = _w.Store.Rows<MembershipPackageSubscription>().Single();
        var oldEnd = old.EndsAt;
        var target = _w.Store.Seed(new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(), MembershipId = member.MembershipId, PackageVersionId = Offer.PackageVersionId, ClientRequestId = Guid.NewGuid(), Status = PackageSubscriptionStatus.PAID, BillingInvoiceId = Guid.NewGuid(), CreatedAt = TestData.Now, DueAt = TestData.Now.AddDays(1), StartsAt = old.EndsAt, EndsAt = old.EndsAt!.Value.AddYears(1), Operation = MembershipPackageOperation.RENEW });
        Invoice(target, "PAID");

        var result = await Activate(target);

        Assert.Equal(TestData.Now, result.Subscription.StartsAt);
        Assert.Equal(TestData.Now, _w.Store.Rows<MembershipPackageSubscription>().Single(t => t.SubscriptionId == old.SubscriptionId).ReplacedAt);
        Assert.Equal(oldEnd, _w.Store.Rows<MembershipPackageSubscription>().Single(t => t.SubscriptionId == old.SubscriptionId).EndsAt);
        Assert.Equal(target.BillingInvoiceId, _w.Store.Rows<Membership>().Single().BillingInvoiceId);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }

    [Fact, UnitCase("FN-028-01", "UTCID02", "A", Pre = "Valid stored state", Input = "Apply now without consent",
        Return = "No date or billing change", Exception = "BusinessException:400")]
    public async Task FN028_01_UTCID02_ConsentIsRequiredBeforeLosingRemainingPeriod()
    {
        var member = ActiveMember();
        var term = _w.Store.Rows<MembershipPackageSubscription>().Single();

        await Expect.Failure(() => Activate(term, false), "REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED");
        Assert.Empty(_w.Billing.Reads);
        Assert.Equal(0, _w.Store.Saves);
    }
}
