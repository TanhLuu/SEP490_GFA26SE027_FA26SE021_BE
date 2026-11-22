using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetMyEventRegistration;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries.GetMyEventRegistration;

public sealed class GetMyEventRegistrationQueryHandlerTests
{
    private readonly EventsWorld w = new();

    private Task<EventRegistrationDto> Read(Guid eventId) =>
        new GetMyEventRegistrationQueryHandler(w.Requests, w.Store, w.Store).Handle(new(TestData.Tenant, eventId), default);

    [Fact]
    public async Task ReturnsOwnRegistration()
    {
        var entity = w.Store.SeedEvent(EventStatus.OPEN);
        var registration = w.Store.SeedRegistration(entity);

        var result = await Read(entity.EventId);

        Assert.Equal(registration.RegistrationId, result.RegistrationId);
        Assert.IsType<ResolveEventParticipantQuery>(Assert.Single(w.Requests.Calls));
    }

    [Fact]
    public async Task RegistrationOfPreviousCompanyIsHidden()
    {
        var entity = w.Store.SeedEvent(EventStatus.OPEN);
        w.Store.SeedRegistration(entity).CompanyId = Guid.NewGuid();

        await Assert.ThrowsAsync<NotFoundException>(() => Read(entity.EventId));
    }

    [Fact]
    public Task NotRegisteredIsNotFound() => Assert.ThrowsAsync<NotFoundException>(() => Read(w.Store.SeedEvent(EventStatus.OPEN).EventId));

    [Fact]
    public Task UnknownEventIsNotFound() => Assert.ThrowsAsync<NotFoundException>(() => Read(Guid.NewGuid()));
}
