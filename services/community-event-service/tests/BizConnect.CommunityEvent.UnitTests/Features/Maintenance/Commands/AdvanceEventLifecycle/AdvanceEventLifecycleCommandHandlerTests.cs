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
        var handler = new AdvanceEventLifecycleCommandHandler(store, store, billing, store, unit, requests, new TestClock());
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

    private static async Task<TestUnit> Advance(EventStore store, Event e, DateTimeOffset now)
    {
        var requests = new TestRequests();
        requests.Returns(false);
        var unit = new TestUnit();
        await new AdvanceEventLifecycleCommandHandler(store, store, new EventBoundary(), store, unit, requests, new TestClock { Now = now }).Handle(new(TestData.Tenant, e.EventId, now), default);
        return unit;
    }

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

    [Fact]
    public async Task APublishedEventThatNeverOpenedClosesAtItsStartAndCompletesAtItsEnd()
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.PUBLISHED);

        await Advance(store, e, e.StartsAt);
        Assert.Equal(EventStatus.CLOSED, e.Status);

        await Advance(store, e, e.EndsAt);
        Assert.Equal(EventStatus.COMPLETED, e.Status);
    }

    [Fact]
    public async Task TheWaitlistEndsWhenRegistrationClosesAndEachCompanyIsTold()
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.OPEN);
        var seated = store.SeedRegistration(e);
        var waiting = store.SeedRegistration(e, occupied: 2);

        var unit = await Advance(store, e, e.StartsAt);

        Assert.Equal((EventStatus.CLOSED, EventRegistrationStatus.CONFIRMED, EventRegistrationStatus.CANCELLED), (e.Status, seated.Status, waiting.Status));
        Assert.Contains(System.Text.Json.JsonSerializer.Serialize(BizConnect.CommunityEvent.Application.IntegrationEvents.CommunityLifecycleMessages.WaitlistClosed).Trim('"'), Assert.Single(unit.Messages).Payload);
    }

    [Fact]
    public async Task AnEventThatHasEndedCompletesByItself()
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.CLOSED);
        var requests = new TestRequests();
        requests.Returns(false);

        await new AdvanceEventLifecycleCommandHandler(store, store, new EventBoundary(), store, new TestUnit(), requests, new TestClock { Now = e.EndsAt }).Handle(new(TestData.Tenant, e.EventId, e.EndsAt), default);

        Assert.Equal(EventStatus.COMPLETED, e.Status);
    }

    [Fact]
    public async Task AnOpenEventPastItsEndClosesAndCompletesInOneRun()
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.OPEN);
        var requests = new TestRequests();
        requests.Returns(false);
        var now = e.EndsAt.AddDays(3);

        await new AdvanceEventLifecycleCommandHandler(store, store, new EventBoundary(), store, new TestUnit(), requests, new TestClock { Now = now }).Handle(new(TestData.Tenant, e.EventId, now), default);

        Assert.Equal(EventStatus.COMPLETED, e.Status);
    }

    [Fact]
    public async Task AnEventStillRunningIsNotCompleted()
    {
        var store = new EventStore();
        var e = store.SeedEvent(EventStatus.CLOSED);
        var requests = new TestRequests();
        requests.Returns(false);
        var now = e.EndsAt.AddTicks(-1);

        await new AdvanceEventLifecycleCommandHandler(store, store, new EventBoundary(), store, new TestUnit(), requests, new TestClock { Now = now }).Handle(new(TestData.Tenant, e.EventId, now), default);

        Assert.Equal(EventStatus.CLOSED, e.Status);
    }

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

        await new AdvanceEventLifecycleCommandHandler(store, store, new EventBoundary(), store, new TestUnit(), requests, new TestClock { Now = now }).Handle(new(TestData.Tenant, e.EventId, now), default);

        Assert.Equal((EventStatus.CLOSED, EventRegistrationStatus.PENDING_PAYMENT), (e.Status, r.Status));
    }

    [Fact]
    public async Task HoldKeptUntilItExpires()
    {
        var (_, r, billing) = await RunAt(TestData.Now.AddMinutes(15).AddTicks(-1));

        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        Assert.Empty(billing.Cancellations);
    }
}
