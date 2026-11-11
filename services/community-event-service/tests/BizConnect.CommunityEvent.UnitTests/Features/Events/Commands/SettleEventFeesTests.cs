using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.SettleEventFees;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-01 View and register for events
public sealed class SettleEventFeesTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();

    [Fact, UnitCase("FN-048-01", "UTCID09", "N", Pre = "Event fee invoice I is PAID in billing", Input = "Settle event fees twice",
        Return = "One payment-verified outcome per run with the same event id (replay-safe)", Exception = "None")]
    public async Task FN048_01_UTCID09_SendsDeterministicPaidOutcome()
    {
        var invoice = Guid.NewGuid();
        var registration = Guid.NewGuid();
        store.Fees.Add(new(TestData.Tenant, Guid.NewGuid(), registration, TestData.Account, TestData.Company, invoice, TestData.Now));
        var billing = new EventBoundary
        {
            Invoice = new(invoice, "PAID")
        };
        var h = new SettleEventFeesCommandHandler(store, billing, client);

        Assert.Equal(1, await h.Handle(new(10), default));
        Assert.Equal(1, await h.Handle(new(10), default));
        var first = Assert.IsType<HandleEventFeePaymentVerifiedCommand>(client.Outcomes[0]);
        var second = Assert.IsType<HandleEventFeePaymentVerifiedCommand>(client.Outcomes[1]);

        Assert.Equal(first.Notice.IntegrationEventId, second.Notice.IntegrationEventId);
        Assert.Equal(registration, first.Notice.RegistrationId);
    }

    [Fact, UnitCase("FN-048-01", "UTCID22", "A", Pre = "Pending event fee whose invoice is not returned by billing", Input = "Settle event fees",
        Return = "0 settled; no outcome sent", Exception = "None")]
    public async Task FN048_01_UTCID22_IgnoresUnmatchedInvoice()
    {
        store.Fees.Add(new(TestData.Tenant, Guid.NewGuid(), Guid.NewGuid(), TestData.Account, TestData.Company, Guid.NewGuid(), TestData.Now));
        var billing = new EventBoundary
        {
            Invoice = new(Guid.NewGuid(), "PAID")
        };

        Assert.Equal(0, await new SettleEventFeesCommandHandler(store, billing, client).Handle(new(10), default));
        Assert.Empty(client.Outcomes);
    }
}
