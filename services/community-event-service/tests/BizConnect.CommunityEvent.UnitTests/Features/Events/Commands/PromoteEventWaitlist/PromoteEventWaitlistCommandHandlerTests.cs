using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.PromoteEventWaitlist;

/// <summary>The oldest waiting registration is promoted only when capacity permits.</summary>
[Trait("Scope", "Core")]
public sealed class PromoteEventWaitlistCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private Task<bool> Execute(PromoteEventWaitlistCommand request, CancellationToken ct = default) =>
        new PromoteEventWaitlistCommandHandler(_w.Store, _w.Store, _w.Unit, _w.Clock, new ActiveAssociation(), _w.Boundary).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task PromotesOldestWaitingEntry()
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

    [Trait("Type", "N")]
    [Fact]
    public async Task LeavesWaitlistWhenFull()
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
