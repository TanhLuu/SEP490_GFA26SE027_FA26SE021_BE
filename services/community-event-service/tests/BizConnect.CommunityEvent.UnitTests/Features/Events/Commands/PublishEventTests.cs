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
        new PublishEventCommandHandler(_w.Store, _w.Unit, _w.Clock, _w.Access, _w.Store, _w.Requests).Handle(request, ct);

    [Fact, UnitCase("FN-047-02", "UTCID08", "N", Pre = "Paid draft with fee; Billing unavailable", Input = "Publish event", Return = "PUBLISHED without contacting Billing")]
    public async Task FN047_02_UTCID08_PublishesPaidEventWithoutBilling()
    {
        var e = _w.Store.SeedEvent(paid: true);
        _w.Boundary.Failure = new InvalidOperationException("Billing must not be called.");
        var result = await Publish(new(TestData.Tenant, e.EventId, new(1)));
        Assert.Equal(EventStatus.PUBLISHED, result.Status);
        Assert.Equal(150000m, result.FeeAmount);
        Assert.Single(_w.Unit.Messages);
    }

    [Fact, UnitCase("FN-047-02", "UTCID09", "A", Pre = "Paid draft missing fee", Input = "Publish event", Return = "Draft retained; no publication event", Exception = "INVALID_EVENT_FEE")]
    public async Task FN047_02_UTCID09_RejectsPaidDraftWithoutFee()
    {
        var e = _w.Store.SeedEvent(paid: true);
        e.FeeAmount = null;
        var error = await Assert.ThrowsAsync<InputValidationException>(() => Publish(new(TestData.Tenant, e.EventId, new(1))));
        Assert.Equal("INVALID_EVENT_FEE", error.Code);
        Assert.Equal(EventStatus.DRAFT, e.Status);
        Assert.Empty(_w.Unit.Messages);
    }

    [Fact, UnitCase("FN-047-02", "UTCID04", "N", Pre = "Valid stored state", Input = "PublishEvent: persists Valid Transition",
        Return = "Persists Valid Transition", Exception = "None")]
    public async Task FN047_02_UTCID04_PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.DRAFT);

        var result = await Publish(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.PUBLISHED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
        Assert.Single(_w.Unit.Messages);
    }
}
