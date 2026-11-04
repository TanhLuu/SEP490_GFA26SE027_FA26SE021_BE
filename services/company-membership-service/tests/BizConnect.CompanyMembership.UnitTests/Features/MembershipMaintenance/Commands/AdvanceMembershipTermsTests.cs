using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Commands.AdvanceMembershipTerms;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipMaintenance.Commands;

// FN-028-05 Apply verified billing and maintain membership terms
public sealed class AdvanceMembershipTermsTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestClock _clock=new();
    private readonly FakeBilling _billing=new();
    private FakeMemberships Members() => new(_store);
    private BillingInvoiceStatusHandlerActions BillingActions() => new(_store,_clock,_billing,Members());
    private Membership ActiveMember() { TestData.ApprovedBusiness(_store); return TestData.Member(_store); }
    private MembershipPackageVersion Offer => _store.Rows<MembershipPackageVersion>().OrderByDescending(v=>v.Version).First();

    private Task Advance() =>
        new AdvanceMembershipTermsCommandHandler(BillingActions(), new FakeMaintenance(_store), _store, Members(), _clock).Handle(new(), default);

    [Fact, UnitCase("FN-028-05", "UTCID06", "B", Pre = "No prepaid next term", Input = "Tick exactly at paid end",
        Return = "Membership expires without extending access", Exception = "None")]
    public async Task FN028_05_UTCID06_ExpiresMembershipAtPaidPeriodEnd()
    {
        var member = ActiveMember();
        _clock.Now = member.EndsAt!.Value;

        await Advance();

        Assert.Equal(MembershipStatus.EXPIRED, _store.Rows<Membership>().Single().Status);
        Assert.Equal("PACKAGE_TERM_ENDED", Assert.Single(_store.Rows<MembershipHistory>()).EventType);
        Assert.Equal(MembershipNotifications.Expired, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-028-05", "UTCID07", "N", Pre = "Current period ends while renewal awaits payment", Input = "Valid request",
        Return = "Pending-fee reservation; no active entitlement", Exception = "None")]
    public async Task FN028_05_UTCID07_UnpaidRenewalRetainsReservedSlotWithoutActiveAccess()
    {
        var member = ActiveMember();
        var end = member.EndsAt!.Value;
        var pending = _store.Seed(new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(), MembershipId = member.MembershipId, PackageVersionId = Offer.PackageVersionId, Status = PackageSubscriptionStatus.PENDING, BillingInvoiceId = Guid.NewGuid(), CreatedAt = TestData.Now, DueAt = end, Operation = MembershipPackageOperation.RENEW });
        _clock.Now = end;

        await Advance();
        var result = _store.Rows<Membership>().Single();

        Assert.Equal(MembershipStatus.PENDING_FEE, result.Status);
        Assert.Equal(pending.BillingInvoiceId, result.BillingInvoiceId);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-028-05", "UTCID08", "N", Pre = "Continuous prepaid next term", Input = "Tick at next start",
        Return = "New invoice/package applied without expiry", Exception = "None")]
    public async Task FN028_05_UTCID08_SwitchesToPrepaidTermAtItsScheduledStart()
    {
        var member = ActiveMember();
        var old = _store.Rows<MembershipPackageSubscription>().Single();
        var start = old.EndsAt!.Value;
        var target = _store.Seed(new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(), MembershipId = member.MembershipId, PackageVersionId = Offer.PackageVersionId, Status = PackageSubscriptionStatus.PAID, BillingInvoiceId = Guid.NewGuid(), CreatedAt = TestData.Now, DueAt = TestData.Now.AddDays(1), StartsAt = start, EndsAt = start.AddYears(1), Operation = MembershipPackageOperation.RENEW });
        member.EndsAt = target.EndsAt;
        _clock.Now = start;

        await Advance();

        Assert.Equal(target.BillingInvoiceId, _store.Rows<Membership>().Single().BillingInvoiceId);
        Assert.Equal(MembershipStatus.ACTIVE, _store.Rows<Membership>().Single().Status);
        Assert.Equal("PACKAGE_TERM_STARTED", Assert.Single(_store.Rows<MembershipHistory>()).EventType);
        Assert.Equal(1, _store.Saves);
    }
}
