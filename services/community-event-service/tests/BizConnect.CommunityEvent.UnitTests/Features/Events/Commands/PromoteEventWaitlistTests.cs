using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-03 Manage registrants and waitlist
public sealed class PromoteEventWaitlistTests
{
    private readonly EventsWorld _w = new();

    private Task<bool> Execute(PromoteEventWaitlistCommand request, CancellationToken ct = default) =>
        new PromoteEventWaitlistCommandHandler(_w.Store, _w.Store, _w.Unit, _w.Clock).Handle(request, ct);

    [Fact, UnitCase("FN-048-03", "UTCID01", "N", Pre = "Valid stored state", Input = "PromoteEventWaitlist: promotes Oldest Waiting Entry",
        Return = "Promotes Oldest Waiting Entry", Exception = "None")]
    public async Task FN048_03_UTCID01_PromotesOldestWaitingEntry()
    {
        var e = TestData.Event(EventStatus.OPEN);
        var r = TestData.Registration(e, 2);
        _w.Store.Events.Add(e);
        _w.Store.Registrations.Add(r);

        var result = await Execute(new(e));

        Assert.True(result);
        Assert.Equal(EventRegistrationStatus.CONFIRMED, r.Status);
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-048-03", "UTCID02", "B", Pre = "Valid stored state", Input = "PromoteEventWaitlist: leaves Waitlist When Full",
        Return = "Leaves Waitlist When Full", Exception = "None")]
    public async Task FN048_03_UTCID02_LeavesWaitlistWhenFull()
    {
        var e = TestData.Event(EventStatus.OPEN);
        e.Capacity = 1;
        var r = _w.Store.SeedRegistration(e, 1);
        _w.Store.Registrations.Add(TestData.Registration(e));

        var result = await Execute(new(e));

        Assert.False(result);
        Assert.Equal(EventRegistrationStatus.WAITLISTED, r.Status);
        Assert.Equal(0, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-048-03", "UTCID04", "N", Pre = "Event registration is CLOSED; one waitlisted entry", Input = "PromoteEventWaitlist",
        Return = "False; entry stays WAITLISTED", Exception = "None")]
    public async Task FN048_03_UTCID04_ClosedEventDoesNotPromote()
    {
        var open = TestData.Event(EventStatus.OPEN);
        var r = TestData.Registration(open, 2);
        var e = TestData.Event(EventStatus.CLOSED);
        r.EventId = e.EventId;
        _w.Store.Events.Add(e);
        _w.Store.Registrations.Add(r);

        Assert.False(await Execute(new(e)));
        Assert.Equal(EventRegistrationStatus.WAITLISTED, r.Status);
        Assert.Equal(0, _w.Store.Flushes);
    }

    [Fact, UnitCase("FN-048-03", "UTCID05", "N", Pre = "Paid OPEN event with a free seat; one waitlisted entry", Input = "PromoteEventWaitlist",
        Return = "Entry moves to PENDING_PAYMENT and a fee request is queued", Exception = "None")]
    public async Task FN048_03_UTCID05_PaidEventPromotionRequestsFee()
    {
        var e = TestData.Event(EventStatus.OPEN, true);
        var r = TestData.Registration(e, 2);
        _w.Store.Events.Add(e);
        _w.Store.Registrations.Add(r);

        Assert.True(await Execute(new(e)));
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, r.Status);
        Assert.NotEmpty(_w.Unit.Messages);
    }

    [Fact, UnitCase("FN-048-03", "UTCID06", "B", Pre = "OPEN event that has just started; one waitlisted entry", Input = "PromoteEventWaitlist at StartsAt",
        Return = "False; entry stays WAITLISTED", Exception = "None")]
    public async Task FN048_03_UTCID06_NoPromotionOnceEventStarts()
    {
        var e = TestData.Event(EventStatus.OPEN);
        var r = TestData.Registration(e, 2);
        _w.Store.Events.Add(e);
        _w.Store.Registrations.Add(r);
        _w.Clock.Now = e.StartsAt;

        Assert.False(await Execute(new(e)));
        Assert.Equal(EventRegistrationStatus.WAITLISTED, r.Status);
    }
}
