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

    [Fact, UnitCase("FN-047-01", "UTCID11", "N", Pre = "AA may create an event", Input = "Paid event, fee 150000", Return = "Event and DTO retain the fee")]
    public async Task FN047_01_UTCID11_CreatesPaidEvent()
    {
        var result = await new CreateEventCommandHandler(world.Store, world.Store, world.Boundary, world.Access, new TestActor(), world.Clock)
            .Handle(new(TestData.Tenant, TestData.EventConfig() with { PaymentRequired = true, FeeAmount = 150000m }), default);
        Assert.Equal(150000m, result.FeeAmount);
        Assert.Equal(150000m, Assert.Single(world.Store.Events).FeeAmount);
    }

    [Fact, UnitCase("FN-047-01", "UTCID12", "A", Pre = "AA may create an event", Input = "Paid event with missing, out of range or fractional fee", Return = "No event saved", Exception = "INVALID_EVENT_FEE")]
    public async Task FN047_01_UTCID12_RejectsInvalidFee()
    {
        foreach (var amount in new decimal?[] { null, 999m, 50000001m, 1000.5m })
        {
            var error = await Assert.ThrowsAsync<InputValidationException>(() =>
                new CreateEventCommandHandler(world.Store, world.Store, world.Boundary, world.Access, new TestActor(), world.Clock)
                    .Handle(new(TestData.Tenant, TestData.EventConfig() with { PaymentRequired = true, FeeAmount = amount }), default));
            Assert.Equal("INVALID_EVENT_FEE", error.Code);
        }
        Assert.Empty(world.Store.Events);
    }

    [Fact, UnitCase("FN-047-01", "UTCID13", "N", Pre = "Draft paid event", Input = "Change fee, then make event free", Return = "Updated fee; free event has null fee")]
    public async Task FN047_01_UTCID13_UpdatesEventFee()
    {
        var e = world.Store.SeedEvent(paid: true);
        var handler = new UpdateEventCommandHandler(world.Store, world.Clock, world.Access, world.Store, world.Requests, world.Unit);
        var config = TestData.EventConfig() with { PaymentRequired = true, FeeAmount = 200000m };
        var paid = await handler.Handle(new(TestData.Tenant, e.EventId, new(e.Version, config)), default);
        Assert.Equal(200000m, paid.FeeAmount);
        var free = await handler.Handle(new(TestData.Tenant, e.EventId, new(e.Version, config with { PaymentRequired = false })), default);
        Assert.Null(free.FeeAmount);
    }

    [Fact, UnitCase("FN-047-01", "UTCID14", "A", Pre = "Draft event", Input = "Enable fee without amount", Return = "No event update", Exception = "INVALID_EVENT_FEE")]
    public async Task FN047_01_UTCID14_RejectsUpdateWithoutFee()
    {
        var e = world.Store.SeedEvent();
        var error = await Assert.ThrowsAsync<InputValidationException>(() =>
            new UpdateEventCommandHandler(world.Store, world.Clock, world.Access, world.Store, world.Requests, world.Unit)
                .Handle(new(TestData.Tenant, e.EventId, new(e.Version, TestData.EventConfig() with { PaymentRequired = true })), default));
        Assert.Equal("INVALID_EVENT_FEE", error.Code);
        Assert.False(e.PaymentRequired);
        Assert.Equal(EventStatus.DRAFT, e.Status);
    }
}
