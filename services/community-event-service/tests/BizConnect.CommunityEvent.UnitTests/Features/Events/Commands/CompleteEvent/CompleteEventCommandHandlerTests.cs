using BizConnect.CommunityEvent.Application.Features.Events.Commands.CompleteEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.CompleteEvent;

public sealed class CompleteEventCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private Task<EventDto> Complete(CompleteEventCommand request, CancellationToken ct = default) =>
        new CompleteEventCommandHandler(_w.Store, _w.Store, _w.Clock, _w.Access, _w.Store, _w.Requests, _w.Unit).Handle(request, ct);

    [Fact]
    public async Task PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.CLOSED);
        _w.Clock.Now = e.EndsAt;

        var result = await Complete(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.COMPLETED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Fact]
    public async Task PendingPaymentBlocksCompletion()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, paid: true);
        _w.Store.SeedRegistration(e).Status = EventRegistrationStatus.PENDING_PAYMENT;
        EventRules.Transition(e, "close", TestData.Now);
        _w.Clock.Now = e.EndsAt;

        await Assert.ThrowsAsync<EventStateException>(() => Complete(new(TestData.Tenant, e.EventId, new(1))));
        Assert.Equal(EventStatus.CLOSED, e.Status);
    }
}
