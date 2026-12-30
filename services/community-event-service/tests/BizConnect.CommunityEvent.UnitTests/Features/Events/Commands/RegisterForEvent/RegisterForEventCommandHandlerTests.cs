using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.RegisterForEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.RegisterForEvent;

/// <summary>Only active members can register, within capacity, payment and duplicate rules.</summary>
[Trait("Scope", "Core")]
public sealed class RegisterForEventCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private Task<EventRegistrationDto> Register(RegisterForEventCommand request, CancellationToken ct = default) =>
        new RegisterForEventCommandHandler(_w.Store, _w.Requests, _w.Unit, _w.Clock, _w.Boundary, _w.Store, _w.Store, _w.Boundary).Handle(request, ct);

    [Trait("Type", "N")]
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

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsDuplicateRegistration()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);
        _w.Store.Registrations.Add(TestData.Registration(e));

        await Assert.ThrowsAsync<ConflictException>(() => Register(new(TestData.Tenant, e.EventId)));
        Assert.Single(_w.Store.Registrations);
        Assert.Equal(0, _w.Store.Flushes);
    }

    [Trait("Type", "N")]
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

    [Trait("Type", "N")]
    [Fact]
    public async Task PaidRegistrationReservesOneSeatAndRequestsOneInvoice()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, paid: true);

        var result = await Register(new(TestData.Tenant, e.EventId));

        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, result.Status);
        var hold = Assert.Single(_w.Store.Registrations);
        Assert.Equal(_w.Clock.Now.AddMinutes(15), hold.HoldExpiresAt);
        var requestId = Assert.Single(_w.Boundary.Provisions);
        Assert.Single(_w.Unit.Messages, m => m.EventId == requestId);
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Trait("Type", "B")]
    [Fact]
    public Task RegistrationAtClosingInstantCannotReserveOrCharge() => ClosedRegistrationCannotReserveASeatOrCharge(EventStatus.OPEN);

    [Trait("Type", "A")]
    [Fact]
    public Task ClosedEventCannotReserveOrCharge() => ClosedRegistrationCannotReserveASeatOrCharge(EventStatus.CLOSED);

    [Trait("Type", "A")]
    [Fact]
    public Task CompanyOutsideTheAssociationCannotRegisterForAPublicEvent() => PublicEventRefuses(membership: null);

    [Trait("Type", "A")]
    [Fact]
    public Task InactiveMemberCannotRegisterForAPublicEvent() => PublicEventRefuses(TestData.Membership);

    /// <summary>A public event is shown to everyone, but only an active member takes a seat or is charged.</summary>
    private async Task PublicEventRefuses(Guid? membership)
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, paid: true);
        Assert.Equal(ContentVisibility.PUBLIC, e.Visibility);
        _w.Requests.Returns(_w.Boundary.Participant with { MembershipId = membership, MembershipActive = false });

        var error = await Assert.ThrowsAsync<ForbiddenException>(() => Register(new(TestData.Tenant, e.EventId)));

        Assert.Equal("EVENT_MEMBERS_ONLY", error.Code);
        Assert.Empty(_w.Store.Registrations);
        Assert.Empty(_w.Boundary.Provisions);
        Assert.Equal(0, _w.Store.Flushes);
    }

    private async Task ClosedRegistrationCannotReserveASeatOrCharge(EventStatus status)
    {
        var e = _w.Store.SeedEvent(status, true);
        // The worker may not have closed the event yet at the exact deadline.
        e.RegistrationClosesAt = status == EventStatus.OPEN ? _w.Clock.Now : _w.Clock.Now.AddMinutes(5);

        await Assert.ThrowsAsync<EventStateException>(() => Register(new(TestData.Tenant, e.EventId)));

        Assert.Empty(_w.Store.Registrations);
        Assert.Empty(_w.Boundary.Provisions);
        Assert.Equal(0, _w.Store.Flushes);
    }
}
