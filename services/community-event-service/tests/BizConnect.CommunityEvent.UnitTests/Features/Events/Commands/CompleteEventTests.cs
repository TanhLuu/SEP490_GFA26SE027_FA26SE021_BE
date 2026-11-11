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

    [Fact, UnitCase("FN-047-03", "UTCID02", "N", Pre = "Event CLOSED; end time reached", Input = "Complete with version 1",
        Return = "Event COMPLETED, version 2; saved once", Exception = "None")]
    public async Task FN047_03_UTCID02_PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.CLOSED);
        _w.Clock.Now = e.EndsAt;

        var result = await Complete(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.COMPLETED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
    }
}
