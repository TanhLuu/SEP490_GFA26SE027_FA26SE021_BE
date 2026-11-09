using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.DispatchEventFee;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-04 Apply trusted event fee billing outcomes
public sealed class DispatchEventFeeTests
{
    private readonly AnnouncementStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();

    [Fact, UnitCase("FN-048-04", "UTCID02", "N", Pre = "Valid stored state", Input = "DispatchEventFee: records Invoice And Completes Durable Request",
        Return = "Records Invoice And Completes Durable Request", Exception = "None")]
    public async Task FN048_04_UTCID02_RecordsInvoiceAndCompletesDurableRequest()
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

    [Fact, UnitCase("FN-048-04", "UTCID03", "A", Pre = "Valid stored state", Input = "DispatchEventFee: retains Request On Billing Failure",
        Return = "Retains Request On Billing Failure", Exception = "None")]
    public async Task FN048_04_UTCID03_RetainsRequestOnBillingFailure()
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

    [Fact, UnitCase("FN-048-04", "UTCID04", "A", Pre = "Valid stored state", Input = "DispatchEventFee: does Not Invoice Cancelled Registration",
        Return = "Does Not Invoice Cancelled Registration", Exception = "None")]
    public async Task FN048_04_UTCID04_DoesNotInvoiceCancelledRegistration()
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
