using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CancelEventRegistration;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.CancelEventRegistration;

/// <summary>Cancellation releases a valid reservation and respects payment restrictions.</summary>
[Trait("Scope", "Core")]
public sealed class CancelEventRegistrationCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private Task<EventRegistrationDto> Cancel(CancelEventRegistrationCommand request, CancellationToken ct = default) =>
        new CancelEventRegistrationCommandHandler(_w.Store, _w.Requests, _w.Boundary, _w.Clock, _w.Store, _w.Unit).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task CancelsOwnPaidHold()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);

        var result = await Cancel(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventRegistrationStatus.CANCELLED, result.Status);
        Assert.Equal(r.RegistrationId, Assert.Single(_w.Boundary.Cancellations));
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task HidesOtherCompanyRegistration()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);
        var r = TestData.Registration(e);
        r.CompanyId = Guid.NewGuid();
        _w.Store.Registrations.Add(r);

        await Assert.ThrowsAsync<NotFoundException>(() => Cancel(new(TestData.Tenant, e.EventId, new(1))));
        Assert.Equal(EventRegistrationStatus.CONFIRMED, r.Status);
        Assert.Empty(_w.Boundary.Cancellations);
        Assert.Equal(0, _w.Store.Flushes);
    }
}
