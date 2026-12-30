using BizConnect.CommunityEvent.Application.Features.Events.Commands.PublishEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.PublishEvent;

/// <summary>Publication requires a valid event and respects the registration schedule.</summary>
[Trait("Scope", "Core")]
public sealed class PublishEventCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private Task<EventDto> Publish(PublishEventCommand request, CancellationToken ct = default) =>
        new PublishEventCommandHandler(_w.Store, _w.Unit, _w.Clock, _w.Access, _w.Store, _w.Requests, _w.Boundary).Handle(request, ct);

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsPaidDraftWithoutFee()
    {
        var e = _w.Store.SeedEvent(paid: true);
        e.FeeAmount = null;
        var error = await Assert.ThrowsAsync<InputValidationException>(() => Publish(new(TestData.Tenant, e.EventId, new(1))));
        Assert.Equal("INVALID_EVENT_FEE", error.Code);
        Assert.Equal(EventStatus.DRAFT, e.Status);
        Assert.Empty(_w.Unit.Messages);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsADraftSavedWithoutSeats()
    {
        var e = _w.Store.SeedEvent();
        e.Capacity = null;
        var error = await Assert.ThrowsAsync<InputValidationException>(() => Publish(new(TestData.Tenant, e.EventId, new(1))));
        Assert.Equal("EVENT_CAPACITY_INVALID", error.Code);
        Assert.Equal(EventStatus.DRAFT, e.Status);
        Assert.Empty(_w.Unit.Messages);
    }

    [Trait("Type", "N")]
    [Theory]
    [InlineData(false, EventStatus.OPEN)]
    [InlineData(true, EventStatus.PUBLISHED)]
    public async Task PublishesOnceAndRespectsSchedule(bool scheduled, EventStatus expected)
    {
        var e = _w.Store.SeedEvent(EventStatus.DRAFT);

        e.RegistrationOpensAt = scheduled ? TestData.Now.AddMinutes(10) : null;
        var result = await Publish(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(expected, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
        Assert.Single(_w.Unit.Messages);
    }
    [Trait("Type", "A")]
    [Theory]
    [InlineData(EventFormat.ONLINE, "EVENT_LINK_REQUIRED")]
    [InlineData(EventFormat.OFFLINE, "EVENT_LOCATION_REQUIRED")]
    public async Task DraftRequiresCompleteLocationBeforePublishing(EventFormat format, string code)
    {
        var e = _w.Store.SeedEvent();
        e.EventFormat = format;
        e.AddressText = null;
        if (format == EventFormat.ONLINE) e.VenueName = null;
        var error = await Assert.ThrowsAsync<InputValidationException>(() => Publish(new(TestData.Tenant, e.EventId, new(e.Version))));
        Assert.Equal(code, error.Code);
        Assert.Equal(EventStatus.DRAFT, e.Status);
        Assert.Empty(_w.Unit.Messages);
    }
}
