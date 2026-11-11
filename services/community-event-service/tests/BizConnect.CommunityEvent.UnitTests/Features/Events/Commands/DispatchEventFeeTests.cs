using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.DispatchEventFee;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-01 View and register for events
public sealed class DispatchEventFeeTests
{
    private readonly AnnouncementStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    [Fact, UnitCase("FN-048-01", "UTCID06", "N", Pre = "Paid event; registration PENDING_PAYMENT; fee request queued", Input = "Dispatch the fee request twice",
        Return = "One invoice created for the event fee and linked to the registration; request PUBLISHED; second run does nothing", Exception = "None")]
    public async Task FN048_01_UTCID06_RecordsInvoiceAndCompletesDurableRequest()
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

    [Fact, UnitCase("FN-048-01", "UTCID14", "A", Pre = "Fee request queued; billing service unavailable", Input = "Dispatch the fee request",
        Return = "Request FAILED with BILLING_UNAVAILABLE; no invoice linked; registration stays PENDING_PAYMENT", Exception = "None")]
    public async Task FN048_01_UTCID14_RetainsRequestOnBillingFailure()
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

    [Fact, UnitCase("FN-048-01", "UTCID15", "A", Pre = "Fee request queued; registration already cancelled", Input = "Dispatch the fee request",
        Return = "No invoice created; request closed as PUBLISHED", Exception = "None")]
    public async Task FN048_01_UTCID15_DoesNotInvoiceCancelledRegistration()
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
