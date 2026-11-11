using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CancelEvent;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-047-03 Cancel or complete event
public sealed class CancelEventTests
{
    private readonly EventsWorld _w = new();

    private Task<EventDto> Cancel(CancelEventCommand request, CancellationToken ct = default) =>
        new CancelEventCommandHandler(_w.Store, _w.Store, _w.Boundary, _w.Clock, _w.Access, _w.Store, _w.Requests, _w.Unit).Handle(request, ct);

    [Fact, UnitCase("FN-047-03", "UTCID01", "N", Pre = "Event OPEN at version 1", Input = "Cancel with version 1",
        Return = "Event CANCELLED, version 2; saved once", Exception = "None")]
    public async Task FN047_03_UTCID01_PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        var result = await Cancel(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.CANCELLED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-047-03", "UTCID03", "A", Pre = "Event OPEN at version 1", Input = "Cancel with version 2",
        Return = "Event stays OPEN; nothing saved", Exception = "EventStateException (stale version)")]
    public async Task FN047_03_UTCID03_RejectsStaleVersion()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        await Assert.ThrowsAsync<EventStateException>(() => Cancel(new(TestData.Tenant, e.EventId, new(2))));
        Assert.Equal(EventStatus.OPEN, e.Status);
        Assert.Equal(0, _w.Store.Flushes);
        Assert.Empty(_w.Unit.Messages);
    }

    [Fact, UnitCase("FN-047-03", "UTCID04", "A", Pre = "Paid event; an attendee has already paid (billing refuses)", Input = "Cancel the event",
        Return = "Event stays OPEN; registration unchanged; nothing saved", Exception = "EventPaymentConflictException EVENT_PAYMENT_ALREADY_COLLECTED")]
    public async Task FN047_03_UTCID04_PreservesEventWhenBillingRejectsCancellation()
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
