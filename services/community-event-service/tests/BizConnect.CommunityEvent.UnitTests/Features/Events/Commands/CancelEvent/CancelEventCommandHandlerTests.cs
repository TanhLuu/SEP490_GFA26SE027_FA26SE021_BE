using BizConnect.CommunityEvent.Application.Features.Events.Commands.CancelEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.CancelEvent;

public sealed class CancelEventCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private Task<EventDto> Cancel(CancelEventCommand request, CancellationToken ct = default) =>
        new CancelEventCommandHandler(_w.Store, _w.Store, _w.Boundary, _w.Clock, _w.Access, _w.Store, _w.Requests, _w.Unit).Handle(request, ct);

    [Fact]
    public async Task PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        var result = await Cancel(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.CANCELLED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Fact]
    public async Task RejectsStaleVersion()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        await Assert.ThrowsAsync<EventStateException>(() => Cancel(new(TestData.Tenant, e.EventId, new(2))));
        Assert.Equal(EventStatus.OPEN, e.Status);
        Assert.Equal(0, _w.Store.Flushes);
        Assert.Empty(_w.Unit.Messages);
    }

    [Fact]
    public async Task PaidEventCancelsFeesKeepingCollectedOnes()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var registration = TestData.Registration(e);
        _w.Store.Registrations.Add(registration);
        e.Status = EventStatus.CLOSED;

        var result = await Cancel(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.CANCELLED, result.Status);
        Assert.Equal([registration.RegistrationId], _w.Boundary.EventCancellations);
        Assert.Empty(_w.Boundary.Cancellations);
        Assert.Equal(EventRegistrationStatus.CANCELLED, registration.Status);
    }

    [Fact]
    public async Task PreservesEventWhenBillingRejectsCancellation()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        _w.Store.Registrations.Add(TestData.Registration(e));
        _w.Boundary.Failure = new EventPaymentConflictException("EVENT_PAYMENT_ALREADY_COLLECTED");

        await Assert.ThrowsAsync<EventPaymentConflictException>(() => Cancel(new(TestData.Tenant, e.EventId, new(1))));
        Assert.Equal(EventStatus.OPEN, e.Status);
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, _w.Store.Registrations[0].Status);
        Assert.Equal(0, _w.Store.Flushes);
    }
}
