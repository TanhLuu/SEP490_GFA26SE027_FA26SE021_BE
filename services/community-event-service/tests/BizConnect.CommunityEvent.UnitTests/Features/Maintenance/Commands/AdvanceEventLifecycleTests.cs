using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceEventLifecycle;

namespace BizConnect.CommunityEvent.UnitTests.Features.Maintenance.Commands;

// FN-049-04 Maintain lifecycle and read engagement evidence
public sealed class AdvanceEventLifecycleTests
{
    [Fact, UnitCase("FN-049-04", "UTCID08", "N", Pre = "Valid stored state", Input = "AdvanceEventLifecycle: cancels Expired Unpaid Hold",
        Return = "Cancels Expired Unpaid Hold", Exception = "None")]
    public async Task FN049_04_UTCID08_CancelsExpiredUnpaidHold()
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.OPEN, true);
        var r = store.SeedRegistration(e);
        var billing = new EventBoundary();
        var unit = new TestUnit();
        var requests = new TestRequests();
        requests.Returns(false);
        var clock = new TestClock
        {
            Now = TestData.Now.AddMinutes(16)
        };

        Assert.True(await new AdvanceEventLifecycleCommandHandler(store, store, billing, store, unit, requests, clock).Handle(new(TestData.Tenant, e.EventId, clock.Now), default));
        Assert.Equal(EventRegistrationStatus.CANCELLED, r.Status);
        Assert.Equal(r.RegistrationId, Assert.Single(billing.Cancellations));
        Assert.Single(unit.Messages);
    }

    [Fact, UnitCase("FN-049-04", "UTCID09", "A", Pre = "Valid stored state", Input = "AdvanceEventLifecycle: keeps Seat When Payment Still Processing",
        Return = "Keeps Seat When Payment Still Processing", Exception = "None")]
    public async Task FN049_04_UTCID09_KeepsSeatWhenPaymentStillProcessing()
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.OPEN, true);
        var r = store.SeedRegistration(e);
        var billing = new EventBoundary();
        var unit = new TestUnit();
        var requests = new TestRequests();
        requests.Returns(false);
        var clock = new TestClock
        {
            Now = TestData.Now.AddMinutes(16)
        };
        billing.Failure = new EventPaymentConflictException("EVENT_PAYMENT_ALREADY_COLLECTED");

        await new AdvanceEventLifecycleCommandHandler(store, store, billing, store, unit, requests, clock).Handle(new(TestData.Tenant, e.EventId, clock.Now), default);

        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        Assert.Empty(unit.Messages);
    }

    [Fact, UnitCase("FN-049-04", "UTCID10", "N", Pre = "Valid stored state", Input = "AdvanceEventLifecycle: confirms Paid Invoice Before Expiring Hold",
        Return = "Confirms Paid Invoice Before Expiring Hold", Exception = "None")]
    public async Task FN049_04_UTCID10_ConfirmsPaidInvoiceBeforeExpiringHold()
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.OPEN, true);
        var r = store.SeedRegistration(e);
        var billing = new EventBoundary();
        var unit = new TestUnit();
        var requests = new TestRequests();
        requests.Returns(false);
        var clock = new TestClock
        {
            Now = TestData.Now.AddMinutes(16)
        };
        r.BillingInvoiceId = billing.Invoice!.InvoiceId;
        billing.Invoice = billing.Invoice with
        {
            Status = "PAID"
        };

        await new AdvanceEventLifecycleCommandHandler(store, store, billing, store, unit, requests, clock).Handle(new(TestData.Tenant, e.EventId, clock.Now), default);

        Assert.Equal(EventRegistrationStatus.CONFIRMED, r.Status);
        Assert.Empty(billing.Cancellations);
        Assert.Single(unit.Messages);
    }
}
