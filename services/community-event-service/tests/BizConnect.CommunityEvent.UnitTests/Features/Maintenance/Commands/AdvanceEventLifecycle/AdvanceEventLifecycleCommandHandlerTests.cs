using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceEventLifecycle;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Maintenance.Commands.AdvanceEventLifecycle;

/// <summary>Automatic transitions protect paid reservations, release expired holds and finish due events.</summary>
[Trait("Scope", "Core")]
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

        await new AdvanceEventLifecycleCommandHandler(store, store, billing, store, new TestUnit(), requests, clock, new ActiveAssociation()).Handle(new(TestData.Tenant, e.EventId, now), default);
        return (store, r, billing);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task PaidCancellationRetriesAfterBillingFailureAndNotifiesOnlyOnce()
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.OPEN, true);
        var r = store.SeedRegistration(e);
        e.Status = EventStatus.CANCELLING;
        var billing = new EventBoundary { Failure = new TimeoutException() };
        var unit = new TestUnit();
        var requests = new TestRequests();
        requests.Returns(false);
        var handler = new AdvanceEventLifecycleCommandHandler(store, store, billing, store, unit, requests, new TestClock(), new ActiveAssociation());
        var command = new AdvanceEventLifecycleCommand(TestData.Tenant, e.EventId, TestData.Now);

        await Assert.ThrowsAsync<TimeoutException>(() => handler.Handle(command, default));
        Assert.Equal(EventStatus.CANCELLING, e.Status);
        Assert.Empty(unit.Messages);
        billing.Failure = null;
        await handler.Handle(command, default);
        await handler.Handle(command, default);

        Assert.Equal(EventStatus.CANCELLED, e.Status);
        Assert.Equal(EventRegistrationStatus.CANCELLED, r.Status);
        Assert.Equal(r.RegistrationId, Assert.Single(billing.EventCancellations));
        Assert.Single(unit.Messages);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task PaidHoldIsConfirmedNotCancelled()
    {
        var (_, r, billing) = await RunAt(TestData.Now.AddMinutes(16), "PAID");

        Assert.Equal(EventRegistrationStatus.CONFIRMED, r.Status);
        Assert.Empty(billing.Cancellations);
    }

    private static async Task<TestUnit> Advance(EventStore store, Event e, DateTimeOffset now)
    {
        var requests = new TestRequests();
        requests.Returns(false);
        var unit = new TestUnit();
        await new AdvanceEventLifecycleCommandHandler(store, store, new EventBoundary(), store, unit, requests, new TestClock { Now = now }, new ActiveAssociation()).Handle(new(TestData.Tenant, e.EventId, now), default);
        return unit;
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task RegistrationOpensByItselfAtTheScheduledTime()
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.PUBLISHED);
        e.RegistrationOpensAt = TestData.Now.AddHours(1);

        await Advance(store, e, TestData.Now.AddMinutes(59));
        Assert.Equal(EventStatus.PUBLISHED, e.Status);

        await Advance(store, e, TestData.Now.AddHours(1));
        Assert.Equal(EventStatus.OPEN, e.Status);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task AnEventThatHasEndedCompletesByItself()
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.CLOSED);
        var requests = new TestRequests();
        requests.Returns(false);

        await new AdvanceEventLifecycleCommandHandler(store, store, new EventBoundary(), store, new TestUnit(), requests, new TestClock { Now = e.EndsAt }, new ActiveAssociation()).Handle(new(TestData.Tenant, e.EventId, e.EndsAt), default);

        Assert.Equal(EventStatus.COMPLETED, e.Status);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task APaymentStillProcessingKeepsTheEventOpenForCompletion()
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.OPEN, true);
        var r = store.SeedRegistration(e);
        r.HoldExpiresAt = e.EndsAt.AddHours(1);
        var requests = new TestRequests();
        requests.Returns(false);
        var now = e.EndsAt;

        await new AdvanceEventLifecycleCommandHandler(store, store, new EventBoundary(), store, new TestUnit(), requests, new TestClock { Now = now }, new ActiveAssociation()).Handle(new(TestData.Tenant, e.EventId, now), default);

        Assert.Equal((EventStatus.CLOSED, EventRegistrationStatus.PENDING_PAYMENT), (e.Status, r.Status));
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task HoldKeptUntilItExpires()
    {
        var (_, r, billing) = await RunAt(TestData.Now.AddMinutes(15).AddTicks(-1));

        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        Assert.Empty(billing.Cancellations);
    }
}
