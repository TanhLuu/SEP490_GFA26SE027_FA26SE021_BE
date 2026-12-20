using BizConnect.CommunityEvent.Application.Features.Events.Commands.CloseEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.CloseEvent;

/// <summary>Closing registration ends the waiting list without ending the event.</summary>
[Trait("Scope", "Core")]
public sealed class CloseEventCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private Task<EventDto> Close(CloseEventCommand request, CancellationToken ct = default) =>
        new CloseEventCommandHandler(_w.Store, _w.Store, _w.Clock, _w.Access, _w.Store, _w.Requests, _w.Unit).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        var result = await Close(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.CLOSED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ClosingRegistrationEndsTheWaitlistWithANotice()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);
        var waiting = _w.Store.SeedRegistration(e, occupied: 2);

        await Close(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventRegistrationStatus.CANCELLED, waiting.Status);
        Assert.Contains(System.Text.Json.JsonSerializer.Serialize(BizConnect.CommunityEvent.Application.IntegrationEvents.CommunityLifecycleMessages.WaitlistClosed).Trim('"'), Assert.Single(_w.Unit.Messages).Payload);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsStaleVersion()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        await Assert.ThrowsAsync<EventStateException>(() => Close(new(TestData.Tenant, e.EventId, new(2))));
        Assert.Equal(EventStatus.OPEN, e.Status);
        Assert.Equal(0, _w.Store.Flushes);
        Assert.Empty(_w.Unit.Messages);
    }
}
