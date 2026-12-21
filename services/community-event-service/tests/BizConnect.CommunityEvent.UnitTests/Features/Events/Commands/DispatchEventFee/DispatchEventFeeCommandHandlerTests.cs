using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.DispatchEventFee;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.DispatchEventFee;

/// <summary>Only valid pending registrations may produce an invoice.</summary>
[Trait("Scope", "Core")]
public sealed class DispatchEventFeeCommandHandlerTests
{
    private readonly AnnouncementStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    [Trait("Type", "N")]
    [Fact]
    public async Task RecordsInvoiceAndCompletesDurableRequest()
    {
        var e = store.Events.SeedEvent(EventStatus.OPEN, true);
        var r = store.Events.SeedRegistration(e);
        var m = EventFeeMessages.Request(e, r);
        store.Messages.Add(m);
        var billing = new EventBoundary();
        var h = new DispatchEventFeeCommandHandler(store, store.Events, billing, unit, clock);

        Assert.True(await h.Handle(new(m.EventId), default));
        Assert.False(await h.Handle(new(m.EventId), default));
        Assert.Equal(billing.Invoice!.InvoiceId, r.BillingInvoiceId);
        Assert.Single(billing.Creations);
        Assert.Equal(e.FeeAmount, billing.InvoicedAmount);
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RetainsRequestOnBillingFailure()
    {
        var e = store.Events.SeedEvent(EventStatus.OPEN, true);
        var r = store.Events.SeedRegistration(e);
        var m = EventFeeMessages.Request(e, r);
        store.Messages.Add(m);
        var billing = new EventBoundary();
        billing.Failure = new ExternalDependencyUnavailableException();

        await new DispatchEventFeeCommandHandler(store, store.Events, billing, unit, clock).Handle(new(m.EventId), default);

        Assert.Equal(OutboxStatus.FAILED, m.Status);
        Assert.Equal("BILLING_UNAVAILABLE", m.LastError);
        Assert.Null(r.BillingInvoiceId);
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task DoesNotInvoiceCancelledRegistration()
    {
        var e = store.Events.SeedEvent(EventStatus.OPEN, true);
        var r = store.Events.SeedRegistration(e);
        var m = EventFeeMessages.Request(e, r);
        store.Messages.Add(m);
        var billing = new EventBoundary();
        EventRegistrationRules.CancelFailedPayment(r, TestData.Now);

        await new DispatchEventFeeCommandHandler(store, store.Events, billing, unit, clock).Handle(new(m.EventId), default);

        Assert.Empty(billing.Creations);
        Assert.Equal(OutboxStatus.PUBLISHED, m.Status);
    }
}
