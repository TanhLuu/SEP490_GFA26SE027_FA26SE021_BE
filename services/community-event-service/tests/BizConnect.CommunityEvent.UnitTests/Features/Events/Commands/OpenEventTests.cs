using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.OpenEvent;
using BizConnect.CommunityEvent.Application.Features.Events;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-047-02 Publish, open and close registration
public sealed class OpenEventTests
{
    private readonly EventsWorld _w = new();

    private Task<EventDto> Open(OpenEventCommand request, CancellationToken ct = default) =>
        new OpenEventCommandHandler(_w.Store, _w.Clock, _w.Access, _w.Store, _w.Requests, _w.Unit).Handle(request, ct);

    [Fact, UnitCase("FN-047-02", "UTCID03", "N", Pre = "Valid stored state", Input = "OpenEvent: persists Valid Transition",
        Return = "Persists Valid Transition", Exception = "None")]
    public async Task FN047_02_UTCID03_PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.PUBLISHED);

        var result = await Open(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.OPEN, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-047-02", "UTCID04", "A", Pre = "Valid stored state", Input = "OpenEvent: rejects Stale Version",
        Return = "No result; mutation is rejected", Exception = "EventStateException")]
    public async Task FN047_02_UTCID04_RejectsStaleVersion()
    {
        var e = _w.Store.SeedEvent(EventStatus.PUBLISHED);

        await Assert.ThrowsAsync<EventStateException>(() => Open(new(TestData.Tenant, e.EventId, new(2))));
        Assert.Equal(EventStatus.PUBLISHED, e.Status);
        Assert.Equal(0, _w.Store.Flushes);
        Assert.Empty(_w.Unit.Messages);
    }
}
