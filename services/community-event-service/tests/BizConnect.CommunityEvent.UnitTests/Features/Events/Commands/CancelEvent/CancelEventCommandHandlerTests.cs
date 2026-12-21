using BizConnect.CommunityEvent.Application.Features.Events.Commands.CancelEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.CancelEvent;

/// <summary>Cancellation must respect attendance and the settlement of paid registrations.</summary>
[Trait("Scope", "Core")]
public sealed class CancelEventCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private readonly MaintenanceStore _runner = new();

    private Task<EventDto> Cancel(CancelEventCommand request, CancellationToken ct = default) =>
        new CancelEventCommandHandler(_w.Store, _w.Store, _w.Clock, _w.Access, _w.Store, _w.Unit, _runner, Microsoft.Extensions.Logging.Abstractions.NullLogger<CancelEventCommandHandler>.Instance).Handle(request, ct);

    [Trait("Type", "A")]
    [Fact]
    public async Task AnEventSomeoneHasCheckedInToCannotBeCancelled()
    {
        var e = _w.Store.SeedEvent(EventStatus.CLOSED);
        _w.Store.Attendance[e.EventId] = 1;
        _w.Clock.Now = e.StartsAt.AddMinutes(10);

        var failure = await Assert.ThrowsAsync<EventStateException>(() => Cancel(new(TestData.Tenant, e.EventId, new(e.Version))));

        Assert.Equal(("EVENT_ALREADY_HELD", EventStatus.CLOSED), (failure.Code, e.Status));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        var result = await Cancel(new(TestData.Tenant, e.EventId, new(1, "Diễn giả vắng mặt")));

        Assert.Equal((EventStatus.CANCELLED, "Diễn giả vắng mặt"), (result.Status, result.CancellationReason));
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task APaidEventWithoutAReasonVoidsNoFee()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        _w.Store.Registrations.Add(TestData.Registration(e));

        await Assert.ThrowsAsync<InputValidationException>(() => Cancel(new(TestData.Tenant, e.EventId, new(1))));

        Assert.Empty(_w.Boundary.EventCancellations);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task PaidCancellationIsDurableBeforeBillingStarts()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var registration = TestData.Registration(e);
        _w.Store.Registrations.Add(registration);
        e.Status = EventStatus.CLOSED;
        _runner.FailedEvent = e.EventId;

        var result = await Cancel(new(TestData.Tenant, e.EventId, new(1, "Diễn giả vắng mặt")));

        Assert.Equal(e.EventId, Assert.Single(_runner.Run));
        Assert.Equal(EventStatus.CANCELLING, result.Status);
        Assert.Empty(_w.Boundary.EventCancellations);
        Assert.Empty(_w.Unit.Messages);
        Assert.NotEqual(EventRegistrationStatus.CANCELLED, registration.Status);
    }
}
