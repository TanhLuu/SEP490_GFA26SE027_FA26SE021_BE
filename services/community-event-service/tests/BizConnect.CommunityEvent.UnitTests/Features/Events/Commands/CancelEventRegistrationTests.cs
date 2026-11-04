using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CancelEventRegistration;
using BizConnect.CommunityEvent.Application.Features.Events;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-02 Cancel own registration
public sealed class CancelEventRegistrationTests
{
    private readonly EventsWorld _w = new();

    private Task<EventRegistrationDto> Cancel(CancelEventRegistrationCommand request, CancellationToken ct = default) =>
        new CancelEventRegistrationCommandHandler(_w.Store, _w.Requests, _w.Boundary, _w.Clock, _w.Store, _w.Unit).Handle(request, ct);

    [Fact, UnitCase("FN-048-02", "UTCID01", "N", Pre = "Valid stored state", Input = "CancelEventRegistration: cancels Own Paid Hold",
        Return = "Cancels Own Paid Hold", Exception = "None")]
    public async Task FN048_02_UTCID01_CancelsOwnPaidHold()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var r = _w.Store.SeedRegistration(e);

        var result = await Cancel(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventRegistrationStatus.CANCELLED, result.Status);
        Assert.Equal(r.RegistrationId, Assert.Single(_w.Boundary.Cancellations));
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-048-02", "UTCID02", "A", Pre = "Valid stored state", Input = "CancelEventRegistration: hides Other Company Registration",
        Return = "No result; mutation is rejected", Exception = "NotFoundException")]
    public async Task FN048_02_UTCID02_HidesOtherCompanyRegistration()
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

    [Fact, UnitCase("FN-048-02", "UTCID03", "A", Pre = "Valid stored state", Input = "CancelEventRegistration: rejects Stale Registration Version",
        Return = "No result; mutation is rejected", Exception = "EventStateException")]
    public async Task FN048_02_UTCID03_RejectsStaleRegistrationVersion()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN, true);
        var row = _w.Store.SeedRegistration(e);

        await Assert.ThrowsAsync<EventStateException>(() => Cancel(new(TestData.Tenant, e.EventId, new(2))));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, row.Status);
        Assert.Empty(_w.Boundary.Cancellations);
        Assert.Equal(0, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-048-02", "UTCID04", "A", Pre = "Confirmed registration; event started one hour ago", Input = "CancelEventRegistration with current version",
        Return = "Registration stays CONFIRMED", Exception = "EventStateException")]
    public async Task FN048_02_UTCID04_CancellationClosesAtEventStart()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);
        var r = _w.Store.SeedRegistration(e);
        _w.Clock.Now = e.StartsAt.AddHours(1);

        await Assert.ThrowsAsync<EventStateException>(() => Cancel(new(TestData.Tenant, e.EventId, new(1))));
        Assert.Equal(EventRegistrationStatus.CONFIRMED, r.Status);
        Assert.Equal(0, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-048-02", "UTCID05", "A", Pre = "Registration already CANCELLED", Input = "CancelEventRegistration again",
        Return = "No second cancellation", Exception = "EventStateException")]
    public async Task FN048_02_UTCID05_CancelledRegistrationCannotBeCancelledAgain()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);
        var r = _w.Store.SeedRegistration(e);
        r.Status = EventRegistrationStatus.CANCELLED;

        await Assert.ThrowsAsync<EventStateException>(() => Cancel(new(TestData.Tenant, e.EventId, new(1))));
        Assert.Empty(_w.Unit.Messages);
        Assert.Equal(0, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-048-02", "UTCID06", "N", Pre = "Confirmed registration of a free event", Input = "CancelEventRegistration with current version",
        Return = "CANCELLED; no billing call; lifecycle message queued", Exception = "None")]
    public async Task FN048_02_UTCID06_FreeEventCancellationSkipsBilling()
    {
        var e = _w.Store.SeedEvent(EventStatus.OPEN);
        _w.Store.SeedRegistration(e);

        var result = await Cancel(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal((EventRegistrationStatus.CANCELLED, TestData.Now), (result.Status, result.CancelledAt));
        Assert.Empty(_w.Boundary.Cancellations);
        Assert.Single(_w.Unit.Messages);
    }

    [Fact, UnitCase("FN-048-02", "UTCID07", "A", Pre = "One open event", Input = "CancelEventRegistration for an unknown event id",
        Return = "Nothing changed", Exception = "NotFoundException")]
    public async Task FN048_02_UTCID07_UnknownEventIsNotFound()
    {
        _w.Store.SeedEvent(EventStatus.OPEN);

        await Assert.ThrowsAsync<NotFoundException>(() => Cancel(new(TestData.Tenant, Guid.NewGuid(), new(1))));
        Assert.Equal(0, _w.Store.Flushes);
    }
}
