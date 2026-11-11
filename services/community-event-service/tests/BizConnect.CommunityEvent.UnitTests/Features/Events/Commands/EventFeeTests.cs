using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CreateEvent;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.UpdateEvent;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands;

public sealed class EventFeeTests
{
    private readonly EventsWorld world = new();

    [Fact, UnitCase("FN-047-01", "UTCID01", "N", Pre = "Draft paid event", Input = "Change fee, then make event free", Return = "Updated fee; free event has null fee")]
    public async Task FN047_01_UTCID01_UpdatesEventFee()
    {
        var e = world.Store.SeedEvent(paid: true);
        var handler = new UpdateEventCommandHandler(world.Store, world.Clock, world.Access, world.Store, world.Requests, world.Unit);
        var config = TestData.EventConfig() with { PaymentRequired = true, FeeAmount = 200000m };
        var paid = await handler.Handle(new(TestData.Tenant, e.EventId, new(e.Version, config)), default);
        Assert.Equal(200000m, paid.FeeAmount);
        var free = await handler.Handle(new(TestData.Tenant, e.EventId, new(e.Version, config with { PaymentRequired = false })), default);
        Assert.Null(free.FeeAmount);
    }

}
