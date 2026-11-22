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
        var handler = new UpdateEventCommandHandler(world.Store, world.Clock, world.Access, world.Store, world.Requests, world.Unit);
        var config = TestData.EventConfig() with { PaymentRequired = true, FeeAmount = 200000m };
        var paid = await handler.Handle(new(TestData.Tenant, e.EventId, new(e.Version, config)), default);
        Assert.Equal(200000m, paid.FeeAmount);
        var free = await handler.Handle(new(TestData.Tenant, e.EventId, new(e.Version, config with { PaymentRequired = false })), default);
        Assert.Null(free.FeeAmount);
    }

    [Fact]
    public async Task MemberWithoutManagePermissionIsRefused()
    {
        var e = world.Store.SeedEvent();
        world.Access.Failure = new ForbiddenException();
        var handler = new UpdateEventCommandHandler(world.Store, world.Clock, world.Access, world.Store, world.Requests, world.Unit);

        await Assert.ThrowsAsync<ForbiddenException>(() => handler.Handle(new(TestData.Tenant, e.EventId, new(e.Version, TestData.EventConfig() with { Title = "Changed" })), default));
        Assert.Equal("Business meeting", e.Title);
    }
}
