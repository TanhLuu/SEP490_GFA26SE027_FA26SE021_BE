using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CompleteEvent;
using BizConnect.CommunityEvent.Application.Features.Events;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-047-03 Cancel or complete event
public sealed class CompleteEventTests
{
    private readonly EventsWorld _w = new();

    private Task<EventDto> Complete(CompleteEventCommand request, CancellationToken ct = default) =>
        new CompleteEventCommandHandler(_w.Store, _w.Store, _w.Clock, _w.Access, _w.Store, _w.Requests, _w.Unit).Handle(request, ct);

    [Fact, UnitCase("FN-047-03", "UTCID04", "N", Pre = "Valid stored state", Input = "CompleteEvent: persists Valid Transition",
        Return = "Persists Valid Transition", Exception = "None")]
    public async Task FN047_03_UTCID04_PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.CLOSED);
        _w.Clock.Now = e.EndsAt;

        var result = await Complete(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.COMPLETED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-047-03", "UTCID05", "A", Pre = "Valid stored state", Input = "CompleteEvent: rejects Stale Version",
        Return = "No result; mutation is rejected", Exception = "EventStateException")]
    public async Task FN047_03_UTCID05_RejectsStaleVersion()
    {
        var e = _w.Store.SeedEvent(EventStatus.CLOSED);
        _w.Clock.Now = e.EndsAt;

        await Assert.ThrowsAsync<EventStateException>(() => Complete(new(TestData.Tenant, e.EventId, new(2))));
        Assert.Equal(EventStatus.CLOSED, e.Status);
        Assert.Equal(0, _w.Store.Flushes);
        Assert.Empty(_w.Unit.Messages);
    }

    [Fact, UnitCase("FN-047-03", "UTCID06", "A", Pre = "Valid stored state", Input = "CompleteEvent: rejects Unsettled Payments",
        Return = "No result; mutation is rejected", Exception = "EventStateException")]
    public async Task FN047_03_UTCID06_RejectsUnsettledPayments()
    {
        var e = TestData.Event(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);
        EventRules.Transition(e, "close", TestData.Now);
        _w.Store.Events.Add(e);
        _w.Clock.Now = e.EndsAt;

        await Assert.ThrowsAsync<EventStateException>(() => Complete(new(TestData.Tenant, e.EventId, new(1))));
        Assert.Equal(EventStatus.CLOSED, e.Status);
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
    }
}
