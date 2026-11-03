using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.UpdateEvent;
using BizConnect.CommunityEvent.Application.Features.Events;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-047-01 Create and update event
public sealed class UpdateEventTests
{
    private readonly EventsWorld _w = new();

    private Task<EventDto> Update(UpdateEventCommand request, CancellationToken ct = default) =>
        new UpdateEventCommandHandler(_w.Store, _w.Clock, _w.Access, _w.Store, _w.Requests, _w.Unit).Handle(request, ct);

    [Fact, UnitCase("FN-047-01", "UTCID06", "N", Pre = "Valid stored state", Input = "UpdateEvent: persists Valid Transition",
        Return = "Persists Valid Transition", Exception = "None")]
    public async Task FN047_01_UTCID06_PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.DRAFT);

        var result = await Update(new(TestData.Tenant, e.EventId, new(1, TestData.EventConfig()with { Title = "Edited" })));

        Assert.Equal(EventStatus.DRAFT, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
    }
}
