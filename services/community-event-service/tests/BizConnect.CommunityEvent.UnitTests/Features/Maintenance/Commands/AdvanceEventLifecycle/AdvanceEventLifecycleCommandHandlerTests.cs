using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceEventLifecycle;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Maintenance.Commands.AdvanceEventLifecycle;

public sealed class AdvanceEventLifecycleCommandHandlerTests
{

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

    [Fact]
    public async Task CancelsExpiredUnpaidHold()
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

    [Fact]
    public async Task PaidHoldIsConfirmedNotCancelled()
    {
        var (_, r, billing) = await RunAt(TestData.Now.AddMinutes(16), "PAID");

        Assert.Equal(EventRegistrationStatus.CONFIRMED, r.Status);
        Assert.Empty(billing.Cancellations);
    }

    [Fact]
    public async Task HoldKeptUntilItExpires()
    {
        var (_, r, billing) = await RunAt(TestData.Now.AddMinutes(15).AddTicks(-1));

        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        Assert.Empty(billing.Cancellations);
    }
}
