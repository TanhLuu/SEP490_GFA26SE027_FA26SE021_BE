using BizConnect.CommunityEvent.Application.Features.Events.Commands.CreateEvent;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.UpdateEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.CommunityEvent.Application.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.UpdateEvent;

/// <summary>Editing respects locked schedules, existing reservations and published terms.</summary>
[Trait("Scope", "Core")]
public sealed class UpdateEventCommandHandlerTests
{
    private readonly EventsWorld world = new();

    [Trait("Type", "N")]
    [Fact]
    public async Task UpdatesEventFee()
    {
        var e = world.Store.SeedEvent(paid: true);
        var handler = new UpdateEventCommandHandler(world.Store, world.Store, world.Clock, world.Access, world.Store, world.Requests, world.Unit);
        var config = TestData.EventConfig() with { PaymentRequired = true, FeeAmount = 200000m };
        var paid = await handler.Handle(new(TestData.Tenant, e.EventId, new(e.Version, config)), default);
        Assert.Equal(200000m, paid.FeeAmount);
        var free = await handler.Handle(new(TestData.Tenant, e.EventId, new(e.Version, config with { PaymentRequired = false })), default);
        Assert.Null(free.FeeAmount);
    }

    private UpdateEventCommandHandler Handler() => new(world.Store, world.Store, world.Clock, world.Access, world.Store, world.Requests, world.Unit);

    [Trait("Type", "A")]
    [Theory]
    [InlineData("fee", "EVENT_PUBLISHED_TERMS_LOCKED")]
    [InlineData("audience", "EVENT_PUBLISHED_TERMS_LOCKED")]
    [InlineData("time-after-start", "EVENT_STARTED_TIMES_LOCKED")]
    public async Task AnnouncedTermsAndStartedTimesStayLocked(string change, string code)
    {
        var e = world.Store.SeedEvent(EventStatus.OPEN);
        var config = change switch
        {
            "fee" => TestData.EventConfig() with { PaymentRequired = true, FeeAmount = 100000m },
            "audience" => TestData.EventConfig() with { Visibility = ContentVisibility.MEMBERS_ONLY },
            _ => TestData.EventConfig() with { EndsAt = TestData.Now.AddHours(6) }
        };
        if (change == "time-after-start")
            world.Clock.Now = e.StartsAt.AddMinutes(5);

        var failure = await Assert.ThrowsAsync<EventStateException>(() => Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, config)), default));

        Assert.Equal(code, failure.Code);
        Assert.Equal(TestData.Now.AddHours(4), e.EndsAt);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CapacityCannotDropBelowTheSeatsTaken()
    {
        var e = world.Store.SeedEvent(EventStatus.OPEN);
        world.Store.SeedRegistration(e);
        world.Store.SeedRegistration(e, occupied: 1);

        var failure = await Assert.ThrowsAsync<InputValidationException>(() => Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, TestData.EventConfig() with { Capacity = 1 })), default));

        Assert.Equal("EVENT_CAPACITY_BELOW_TAKEN", failure.Code);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task PublishedFormatCannotChange()
    {
        var e = world.Store.SeedEvent(EventStatus.PUBLISHED);
        var changes = TestData.EventConfig() with { EventFormat = EventFormat.ONLINE, VenueName = null, AddressText = null, OnlineUrl = "https://meet.example.org" };
        var error = await Assert.ThrowsAsync<EventStateException>(() => Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, changes)), default));
        Assert.Equal("EVENT_FORMAT_LOCKED", error.Code);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task LiveEventCannotMoveToAnotherHall()
    {
        var e = world.Store.SeedEvent(EventStatus.CLOSED);
        world.Clock.Now = e.StartsAt;
        var changes = TestData.EventConfig() with { VenueName = "Other hall" };
        var error = await Assert.ThrowsAsync<EventStateException>(() => Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, changes)), default));
        Assert.Equal("EVENT_LOCATION_LOCKED", error.Code);
    }
}
