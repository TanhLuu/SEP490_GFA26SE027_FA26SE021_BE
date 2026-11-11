using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceEventLifecycle;

namespace BizConnect.CommunityEvent.UnitTests.Features.Maintenance.Commands;

// FN-048-01 View and register for events
public sealed class AdvanceEventLifecycleTests
{
    [Fact, UnitCase("FN-048-01", "UTCID10", "N", Pre = "Paid event; unpaid registration hold older than 15 minutes", Input = "Run event lifecycle maintenance",
        Return = "Registration CANCELLED; invoice cancellation requested; notice queued", Exception = "None")]
    public async Task FN048_01_UTCID10_CancelsExpiredUnpaidHold()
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

    private static async Task<(EventStore Store, EventRegistration Registration, EventBoundary Billing)> RunAt(DateTimeOffset now, string? invoiceStatus = null)
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.OPEN, true);
        var r = store.SeedRegistration(e);
        var billing = new EventBoundary();
        if (invoiceStatus is not null)
        {
            r.BillingInvoiceId = Guid.NewGuid();
            billing.Invoice = new(r.BillingInvoiceId.Value, invoiceStatus);
        }
        var requests = new TestRequests();
        requests.Returns(false);
        var clock = new TestClock { Now = now };

        await new AdvanceEventLifecycleCommandHandler(store, store, billing, store, new TestUnit(), requests, clock).Handle(new(TestData.Tenant, e.EventId, now), default);
        return (store, r, billing);
    }

    [Fact, UnitCase("FN-048-01", "UTCID26", "A", Pre = "Paid event; hold older than 15 minutes but billing already shows the invoice PAID", Input = "Run event lifecycle maintenance",
        Return = "Registration CONFIRMED from the paid invoice; nothing cancelled", Exception = "None")]
    public async Task FN048_01_UTCID26_PaidHoldIsConfirmedNotCancelled()
    {
        var (_, r, billing) = await RunAt(TestData.Now.AddMinutes(16), "PAID");

        Assert.Equal(EventRegistrationStatus.CONFIRMED, r.Status);
        Assert.Empty(billing.Cancellations);
    }

    [Fact, UnitCase("FN-048-01", "UTCID31", "B", Pre = "Paid event; unpaid hold lasts 15 minutes", Input = "Run maintenance one tick before the hold expires",
        Return = "Registration stays PENDING_PAYMENT; no invoice cancellation", Exception = "None")]
    public async Task FN048_01_UTCID31_HoldKeptUntilItExpires()
    {
        var (_, r, billing) = await RunAt(TestData.Now.AddMinutes(15).AddTicks(-1));

        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        Assert.Empty(billing.Cancellations);
    }
}
