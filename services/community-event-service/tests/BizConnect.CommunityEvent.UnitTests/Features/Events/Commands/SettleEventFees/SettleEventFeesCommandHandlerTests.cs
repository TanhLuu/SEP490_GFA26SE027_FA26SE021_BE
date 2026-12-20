using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.SettleEventFees;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.SettleEventFees;

/// <summary>Reconciliation matches invoices to registrations and emits stable payment outcomes.</summary>
[Trait("Scope", "Core")]
public sealed class SettleEventFeesCommandHandlerTests
{
    private readonly AnnouncementStore store = new();
    private readonly AnnouncementClient client = new();

    [Trait("Type", "N")]
    [Fact]
    public async Task SendsDeterministicPaidOutcome()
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

    [Trait("Type", "A")]
    [Fact]
    public async Task IgnoresUnmatchedInvoice()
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
