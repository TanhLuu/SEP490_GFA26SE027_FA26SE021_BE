using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.RegisterForEvent;
using BizConnect.CommunityEvent.Application.Features.Events;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-01 View and register for events
public sealed class RegisterForEventTests
{
    private readonly EventsWorld _w = new();

    private Task<EventRegistrationDto> Register(RegisterForEventCommand request, CancellationToken ct = default) =>
        new RegisterForEventCommandHandler(_w.Store, _w.Requests, _w.Unit, _w.Clock, _w.Boundary, _w.Store).Handle(request, ct);

    [Fact, UnitCase("FN-048-01", "UTCID01", "N", Pre = "Free event OPEN; eligible member", Input = "Register for the event",
        Return = "Registration CONFIRMED; no invoice requested", Exception = "None")]
    public async Task FN048_01_UTCID01_ConfirmsFreeRegistration()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        var result = await Register(new(TestData.Tenant, e.EventId));

        Assert.Equal(EventRegistrationStatus.CONFIRMED, result.Status);
        Assert.Single(_w.Store.Registrations);
        Assert.Equal(1, _w.Store.Flushes);
        Assert.Empty(_w.Boundary.Provisions);
    }

    [Fact, UnitCase("FN-048-01", "UTCID12", "A", Pre = "Caller already registered for the event", Input = "Register again",
        Return = "Still one registration; nothing saved", Exception = "ConflictException")]
    public async Task FN048_01_UTCID12_RejectsDuplicateRegistration()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);
        _w.Store.Registrations.Add(TestData.Registration(e));

        await Assert.ThrowsAsync<ConflictException>(() => Register(new(TestData.Tenant, e.EventId)));
        Assert.Single(_w.Store.Registrations);
        Assert.Equal(0, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-048-01", "UTCID28", "B", Pre = "Event capacity 1 already taken by another account", Input = "Register for the event",
        Return = "Registration WAITLISTED; occupied seats stay 1", Exception = "None")]
    public async Task FN048_01_UTCID28_WaitlistsAtCapacity()
    {
        var e = TestData.Event(EventStatus.OPEN);
        e.Capacity = 1;
        _w.Store.Events.Add(e);
        var other = TestData.Registration(e);
        other.AccountId = Guid.NewGuid();
        _w.Store.Registrations.Add(other);

        var result = await Register(new(TestData.Tenant, e.EventId));

        Assert.Equal(EventRegistrationStatus.WAITLISTED, result.Status);
        Assert.Empty(_w.Boundary.Provisions);
        Assert.Equal(1, await _w.Store.OccupiedAsync(e.EventId, default));
    }

    [Fact, UnitCase("FN-048-01", "UTCID25", "A", Pre = "One OPEN event", Input = "RegisterForEvent for an unknown event id",
        Return = "No registration", Exception = "NotFoundException")]
    public async Task FN048_01_UTCID25_UnknownEventIsNotFound()
    {
        _w.Store.SeedEvent(EventStatus.OPEN);

        await Assert.ThrowsAsync<NotFoundException>(() => Register(new(TestData.Tenant, Guid.NewGuid())));
        Assert.Empty(_w.Store.Registrations);
        Assert.Equal(0, _w.Store.Flushes);
    }
}
