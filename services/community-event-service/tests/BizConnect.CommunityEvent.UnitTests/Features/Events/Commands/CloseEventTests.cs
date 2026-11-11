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

    [Fact, UnitCase("FN-047-02", "UTCID01", "N", Pre = "Event OPEN at version 1", Input = "Close registration with version 1",
        Return = "Event CLOSED, version 2; saved once", Exception = "None")]
    public async Task FN047_02_UTCID01_PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        var result = await Close(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.CLOSED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-047-02", "UTCID05", "A", Pre = "Event OPEN at version 1", Input = "Close with version 2",
        Return = "Event stays OPEN; nothing saved", Exception = "EventStateException (stale version)")]
    public async Task FN047_02_UTCID05_RejectsStaleVersion()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        await Assert.ThrowsAsync<EventStateException>(() => Close(new(TestData.Tenant, e.EventId, new(2))));
        Assert.Equal(EventStatus.OPEN, e.Status);
        Assert.Equal(0, _w.Store.Flushes);
        Assert.Empty(_w.Unit.Messages);
    }
}
