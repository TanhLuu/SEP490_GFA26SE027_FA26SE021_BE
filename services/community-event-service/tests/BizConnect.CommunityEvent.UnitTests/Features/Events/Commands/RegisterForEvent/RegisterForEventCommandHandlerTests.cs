using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.RegisterForEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.RegisterForEvent;

public sealed class RegisterForEventCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private Task<EventRegistrationDto> Register(RegisterForEventCommand request, CancellationToken ct = default) =>
        new RegisterForEventCommandHandler(_w.Store, _w.Requests, _w.Unit, _w.Clock, _w.Boundary, _w.Store).Handle(request, ct);

    [Fact]
    public async Task ConfirmsFreeRegistration()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);

        var result = await Register(new(TestData.Tenant, e.EventId));

        Assert.Equal(EventRegistrationStatus.CONFIRMED, result.Status);
        Assert.Single(_w.Store.Registrations);
        Assert.Equal(1, _w.Store.Flushes);
        Assert.Empty(_w.Boundary.Provisions);
    }

    [Fact]
    public async Task RejectsDuplicateRegistration()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);
        _w.Store.Registrations.Add(TestData.Registration(e));

        await Assert.ThrowsAsync<ConflictException>(() => Register(new(TestData.Tenant, e.EventId)));
        Assert.Single(_w.Store.Registrations);
        Assert.Equal(0, _w.Store.Flushes);
    }

    [Fact]
    public async Task WaitlistsAtCapacity()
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

    [Fact]
    public async Task UnknownEventIsNotFound()
    {
        _w.Store.SeedEvent(EventStatus.OPEN);

        await Assert.ThrowsAsync<NotFoundException>(() => Register(new(TestData.Tenant, Guid.NewGuid())));
        Assert.Empty(_w.Store.Registrations);
        Assert.Equal(0, _w.Store.Flushes);
    }
}
