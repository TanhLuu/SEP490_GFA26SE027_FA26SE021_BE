using BizConnect.CommunityEvent.Application.Features.Events.Commands.PublishEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.PublishEvent;

public sealed class PublishEventCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private Task<EventDto> Publish(PublishEventCommand request, CancellationToken ct = default) =>
        new PublishEventCommandHandler(_w.Store, _w.Unit, _w.Clock, _w.Access, _w.Store, _w.Requests).Handle(request, ct);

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

    [Fact]
    public async Task PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.DRAFT);

        var result = await Publish(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.PUBLISHED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
        Assert.Single(_w.Unit.Messages);
    }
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
