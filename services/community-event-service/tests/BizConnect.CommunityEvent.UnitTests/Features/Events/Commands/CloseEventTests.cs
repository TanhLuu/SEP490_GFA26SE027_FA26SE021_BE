using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CloseEvent;
using BizConnect.CommunityEvent.Application.Features.Events;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-047-02 Publish, open and close registration
public sealed class CloseEventTests
{
    private readonly EventsWorld _w = new();

    private Task<EventDto> Close(CloseEventCommand request, CancellationToken ct = default) =>
        new CloseEventCommandHandler(_w.Store, _w.Clock, _w.Access, _w.Store, _w.Requests, _w.Unit).Handle(request, ct);

    [Fact, UnitCase("FN-047-02", "UTCID01", "N", Pre = "Valid stored state", Input = "CloseEvent: persists Valid Transition",
        Return = "Persists Valid Transition", Exception = "None")]
    public async Task FN047_02_UTCID01_PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        var result = await Close(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.CLOSED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-047-02", "UTCID02", "A", Pre = "Valid stored state", Input = "CloseEvent: rejects Stale Version",
        Return = "No result; mutation is rejected", Exception = "EventStateException")]
    public async Task FN047_02_UTCID02_RejectsStaleVersion()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        await Assert.ThrowsAsync<EventStateException>(() => Close(new(TestData.Tenant, e.EventId, new(2))));
        Assert.Equal(EventStatus.OPEN, e.Status);
        Assert.Equal(0, _w.Store.Flushes);
        Assert.Empty(_w.Unit.Messages);
    }
}
