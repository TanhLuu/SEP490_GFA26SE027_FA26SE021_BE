using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PublishEvent;
using BizConnect.CommunityEvent.Application.Features.Events;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-047-02 Publish, open and close registration
public sealed class PublishEventTests
{
    private readonly EventsWorld _w = new();

    private Task<EventDto> Publish(PublishEventCommand request, CancellationToken ct = default) =>
        new PublishEventCommandHandler(_w.Store, _w.Boundary, _w.Unit, _w.Clock, _w.Access, _w.Store, _w.Requests).Handle(request, ct);

    [Fact, UnitCase("FN-047-02", "UTCID05", "N", Pre = "Valid stored state", Input = "PublishEvent: persists Valid Transition",
        Return = "Persists Valid Transition", Exception = "None")]
    public async Task FN047_02_UTCID05_PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.DRAFT);

        var result = await Publish(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.PUBLISHED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
        Assert.Single(_w.Unit.Messages);
    }

    [Fact, UnitCase("FN-047-02", "UTCID06", "A", Pre = "Valid stored state", Input = "PublishEvent: rejects Stale Version",
        Return = "No result; mutation is rejected", Exception = "EventStateException")]
    public async Task FN047_02_UTCID06_RejectsStaleVersion()
    {
        var e = _w.Store.SeedEvent(EventStatus.DRAFT);

        await Assert.ThrowsAsync<EventStateException>(() => Publish(new(TestData.Tenant, e.EventId, new(2))));
        Assert.Equal(EventStatus.DRAFT, e.Status);
        Assert.Equal(0, _w.Store.Flushes);
        Assert.Empty(_w.Unit.Messages);
    }
}
