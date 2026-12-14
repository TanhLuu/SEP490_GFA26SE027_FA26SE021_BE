using BizConnect.CommunityEvent.Application.Features.Events.Commands.OpenEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.CommunityEvent.Application.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Commands.OpenEvent;

public sealed class OpenEventCommandHandlerTests
{
    private readonly EventsWorld _w = new();

    private Task<EventDto> Open(OpenEventCommand request, CancellationToken ct = default) =>
        new OpenEventCommandHandler(_w.Store, _w.Clock, _w.Access, _w.Store, _w.Requests, _w.Unit).Handle(request, ct);

    [Fact]
    public async Task PersistsValidTransition()
    {
        var e = _w.Store.SeedEvent(EventStatus.PUBLISHED);

        var result = await Open(new(TestData.Tenant, e.EventId, new(1)));

        Assert.Equal(EventStatus.OPEN, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, _w.Store.Flushes);
    }

    [Fact]
    public async Task ScheduledRegistrationCannotBeOpenedEarly()
    {
        var e = _w.Store.SeedEvent(EventStatus.PUBLISHED);
        e.RegistrationOpensAt = _w.Clock.Now.AddHours(1);

        var failure = await Assert.ThrowsAsync<EventStateException>(() => Open(new(TestData.Tenant, e.EventId, new(1))));

        Assert.Equal(("EVENT_REGISTRATION_NOT_YET_OPEN", EventStatus.PUBLISHED), (failure.Code, e.Status));
    }

    [Fact]
    public async Task ScheduledRegistrationOpensOnceItsTimeHasCome()
    {
        var e = _w.Store.SeedEvent(EventStatus.PUBLISHED);
        e.RegistrationOpensAt = _w.Clock.Now.AddMinutes(-1);

        Assert.Equal(EventStatus.OPEN, (await Open(new(TestData.Tenant, e.EventId, new(1)))).Status);
    }

    [Fact]
    public Task UnknownEventIsNotFound() => Assert.ThrowsAsync<NotFoundException>(() => Open(new(TestData.Tenant, Guid.NewGuid(), new(1))));
}
