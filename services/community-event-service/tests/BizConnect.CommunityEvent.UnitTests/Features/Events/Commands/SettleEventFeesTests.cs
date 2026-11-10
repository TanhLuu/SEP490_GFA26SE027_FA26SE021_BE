using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.SettleEventFees;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-04 Apply trusted event fee billing outcomes
public sealed class SettleEventFeesTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();

    [Fact, UnitCase("FN-048-04", "UTCID13", "N", Pre = "Valid stored state", Input = "SettleEventFees: sends Deterministic Paid Outcome",
        Return = "Sends Deterministic Paid Outcome", Exception = "None")]
    public async Task FN048_04_UTCID13_SendsDeterministicPaidOutcome()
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

    [Fact, UnitCase("FN-048-04", "UTCID14", "A", Pre = "Valid stored state", Input = "SettleEventFees: ignores Unmatched Invoice",
        Return = "Ignores Unmatched Invoice", Exception = "None")]
    public async Task FN048_04_UTCID14_IgnoresUnmatchedInvoice()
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
