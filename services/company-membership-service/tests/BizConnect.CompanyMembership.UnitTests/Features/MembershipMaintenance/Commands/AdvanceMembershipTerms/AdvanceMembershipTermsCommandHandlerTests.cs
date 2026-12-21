using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Commands.AdvanceMembershipTerms;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipMaintenance.Commands.AdvanceMembershipTerms;

/// <summary>
/// Paid terms advance when scheduled and expire at their end. An unpaid renewal keeps its reserved slot only as PENDING_FEE.
/// </summary>
[Trait("Scope", "Core")]
public sealed class AdvanceMembershipTermsCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestClock _clock = new();
    private readonly FakeBilling _billing = new();
    private FakeMemberships Members() => new(_store);
    private BillingInvoiceStatusHandlerActions BillingActions() => new(_store, _clock, _billing, Members());
    private Membership ActiveMember() { TestData.ApprovedBusiness(_store); return TestData.Member(_store); }

    private Task Advance() =>
        new AdvanceMembershipTermsCommandHandler(BillingActions(), new FakeMaintenance(_store), _store, Members(), _clock).Handle(new(), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ExpiresMembershipAtPaidPeriodEnd()
    {
        var member = ActiveMember();
        _clock.Now = member.EndsAt!.Value;

        await Advance();

        Assert.Equal(MembershipStatus.EXPIRED, _store.Rows<Membership>().Single().Status);
        Assert.Equal("PACKAGE_TERM_ENDED", Assert.Single(_store.Rows<MembershipHistory>()).EventType);
        Assert.Equal(MembershipNotifications.Expired, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task TermIsActiveUntilItsLastTick()
    {
        var member = ActiveMember();
        _clock.Now = member.EndsAt!.Value.AddTicks(-1);

        await Advance();

        Assert.Equal(MembershipStatus.ACTIVE, Assert.Single(_store.Rows<Membership>()).Status);
        Assert.Empty(_store.Rows<MembershipHistory>());
        Assert.Empty(_store.Rows<OutboxMessage>());
    }
}
