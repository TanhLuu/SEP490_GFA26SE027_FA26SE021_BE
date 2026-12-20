using BizConnect.CommunityEvent.Application.Features.Events.Commands.CreateEvent;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.UpdateEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.CommunityEvent.Application.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.UpdateEvent;

public sealed class UpdateEventCommandHandlerTests
{
    private readonly EventsWorld world = new();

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

    [Fact]
    public async Task APublishedEventCanBeMovedAndRegistrantsAreTold()
    {
        var e = world.Store.SeedEvent(EventStatus.OPEN);
        world.Store.SeedRegistration(e);
        var moved = TestData.EventConfig() with { StartsAt = TestData.Now.AddHours(3), EndsAt = TestData.Now.AddHours(5), VenueName = "Hall B" };

        var result = await Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, moved)), default);

        Assert.Equal((EventStatus.OPEN, "Hall B", TestData.Now.AddHours(3)), (result.Status, result.VenueName, result.StartsAt));
        Assert.Contains("EVENT_REGISTRATION_UPDATED", Assert.Single(world.Unit.Messages).Payload);
    }

    [Fact]
    public async Task WordingChangesDoNotNotifyAnyone()
    {
        var e = world.Store.SeedEvent(EventStatus.OPEN);
        world.Store.SeedRegistration(e);

        await Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, TestData.EventConfig() with { Description = "Updated agenda" })), default);

        Assert.Equal("Updated agenda", e.Description);
        Assert.Empty(world.Unit.Messages);
    }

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

    [Fact]
    public async Task ClosedRegistrationKeepsItsTimesButTheRestCanChange()
    {
        var e = world.Store.SeedEvent(EventStatus.CLOSED);
        var moved = TestData.EventConfig() with { RegistrationClosesAt = e.StartsAt.AddMinutes(-30) };

        var failure = await Assert.ThrowsAsync<EventStateException>(() => Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, moved)), default));
        Assert.Equal("EVENT_REGISTRATION_TIMES_LOCKED", failure.Code);

        await Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, TestData.EventConfig() with { Description = "Updated agenda" })), default);
        Assert.Equal("Updated agenda", e.Description);
    }

    [Fact]
    public async Task CapacityCannotDropBelowTheSeatsTaken()
    {
        var e = world.Store.SeedEvent(EventStatus.OPEN);
        world.Store.SeedRegistration(e);
        world.Store.SeedRegistration(e, occupied: 1);

        var failure = await Assert.ThrowsAsync<InputValidationException>(() => Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, TestData.EventConfig() with { Capacity = 1 })), default));

        Assert.Equal("EVENT_CAPACITY_BELOW_TAKEN", failure.Code);
    }

    [Fact]
    public async Task MemberWithoutManagePermissionIsRefused()
    {
        var e = world.Store.SeedEvent();
        world.Access.Failure = new ForbiddenException();
        var handler = new UpdateEventCommandHandler(world.Store, world.Store, world.Clock, world.Access, world.Store, world.Requests, world.Unit);

        await Assert.ThrowsAsync<ForbiddenException>(() => handler.Handle(new(TestData.Tenant, e.EventId, new(e.Version, TestData.EventConfig() with { Title = "Changed" })), default));
        Assert.Equal("Business meeting", e.Title);
    }

    [Fact]
    public async Task ClearingPublishedScheduleOpensRegistration()
    {
        var e = world.Store.SeedEvent(EventStatus.PUBLISHED);
        var changes = TestData.EventConfig() with { RegistrationOpensAt = null };
        var result = await Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, changes)), default);
        Assert.Equal(EventStatus.OPEN, result.Status);
    }

    [Fact]
    public async Task PublishedFormatCannotChange()
    {
        var e = world.Store.SeedEvent(EventStatus.PUBLISHED);
        var changes = TestData.EventConfig() with { EventFormat = EventFormat.ONLINE, VenueName = null, AddressText = null, OnlineUrl = "https://meet.example.org" };
        var error = await Assert.ThrowsAsync<EventStateException>(() => Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, changes)), default));
        Assert.Equal("EVENT_FORMAT_LOCKED", error.Code);
    }

    [Fact]
    public async Task LiveEventCannotMoveToAnotherHall()
    {
        var e = world.Store.SeedEvent(EventStatus.CLOSED);
        world.Clock.Now = e.StartsAt;
        var changes = TestData.EventConfig() with { VenueName = "Other hall" };
        var error = await Assert.ThrowsAsync<EventStateException>(() => Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, changes)), default));
        Assert.Equal("EVENT_LOCATION_LOCKED", error.Code);
    }

    [Fact]
    public async Task LiveMeetingCanReplaceItsLinkWithoutSendingItInNotifications()
    {
        var e = world.Store.SeedEvent(EventStatus.OPEN);
        e.EventFormat = EventFormat.ONLINE;
        e.VenueName = e.AddressText = null;
        e.OnlineUrl = "https://meet.example.org/old";
        world.Store.SeedRegistration(e);
        var waiting = world.Store.SeedRegistration(e, occupied: 2);
        waiting.AccountId = Guid.NewGuid();
        e.Status = EventStatus.CLOSED;
        world.Clock.Now = e.StartsAt;
        var changes = TestData.EventConfig() with { EventFormat = EventFormat.ONLINE, VenueName = null, AddressText = null, OnlineUrl = "https://meet.example.org/new" };
        var result = await Handler().Handle(new(TestData.Tenant, e.EventId, new(e.Version, changes)), default);
        Assert.Equal(changes.OnlineUrl, result.OnlineUrl);
        var payload = Assert.Single(world.Unit.Messages).Payload;
        Assert.Contains(TestData.Account.ToString(), payload);
        Assert.DoesNotContain(waiting.AccountId.ToString(), payload);
        Assert.DoesNotContain("meet.example.org", payload);
    }
}
