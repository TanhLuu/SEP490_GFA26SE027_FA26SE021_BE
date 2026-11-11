using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

// FN-048-03 Manage the registrant list
public sealed class PromoteEventWaitlistTests
{
    private readonly EventsWorld _w = new();

    private Task<bool> Execute(PromoteEventWaitlistCommand request, CancellationToken ct = default) =>
        new PromoteEventWaitlistCommandHandler(_w.Store, _w.Store, _w.Unit, _w.Clock).Handle(request, ct);

    [Fact, UnitCase("FN-048-03", "UTCID01", "N", Pre = "Event OPEN with a free seat; one WAITLISTED registration", Input = "Promote the waitlist",
        Return = "Oldest waiting registration CONFIRMED; saved once", Exception = "None")]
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

    [Fact, UnitCase("FN-048-03", "UTCID03", "B", Pre = "Event capacity 1 already taken; one WAITLISTED registration", Input = "Promote the waitlist",
        Return = "Nothing promoted; registration stays WAITLISTED; nothing saved", Exception = "None")]
    public async Task FN048_03_UTCID03_LeavesWaitlistWhenFull()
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

}
