using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries.GetEvent;

public sealed class GetEventQueryHandlerTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetEventQueryHandlerTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    private Task<EventDto> Read(GetEventQuery request, CancellationToken ct = default) =>
        new GetEventQueryHandler(requests, store, access).Handle(request, ct);

    [Fact]
    public async Task ReturnsManagementDraft()
    {
        var e = store.SeedEvent();

        var result = await Read(new(TestData.Tenant, e.EventId));

        Assert.Equal(e.EventId, result.EventId);
        Assert.Equal((0, 0, 0), (result.RegisteredCount, result.PendingPaymentCount, result.WaitlistedCount));
        Assert.Empty(requests.Calls);
    }

    [Fact]
    public async Task CountsOnlyCurrentEventRegistrationsByStatus()
    {
        var e = store.SeedEvent(EventStatus.OPEN, paid: true);
        foreach (var status in new[] { EventRegistrationStatus.CONFIRMED, EventRegistrationStatus.CONFIRMED,
            EventRegistrationStatus.PENDING_PAYMENT, EventRegistrationStatus.WAITLISTED, EventRegistrationStatus.CANCELLED })
        {
            var registration = store.SeedRegistration(e);
            registration.Status = status;
        }
        store.SeedRegistration(store.SeedEvent(EventStatus.OPEN));

        var result = await Read(new(TestData.Tenant, e.EventId));

        Assert.Equal((2, 1, 1), (result.RegisteredCount, result.PendingPaymentCount, result.WaitlistedCount));
    }

    [Fact]
    public async Task EligibleBusinessSeesTheSameCounts()
    {
        access.Failure = new ForbiddenException();
        var e = store.SeedEvent(EventStatus.OPEN);
        store.SeedRegistration(e);

        var result = await Read(new(TestData.Tenant, e.EventId));

        Assert.Equal((1, 0, 0), (result.RegisteredCount, result.PendingPaymentCount, result.WaitlistedCount));
        Assert.Single(requests.Calls);
    }

    [Fact]
    public async Task BusinessCannotReadDraftCounts()
    {
        access.Failure = new ForbiddenException();
        var e = store.SeedEvent();

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(TestData.Tenant, e.EventId)));

        Assert.Equal(0, store.RegistrationCountReads);
    }

    [Fact]
    public async Task AnotherTenantCannotReadEventCounts()
    {
        var e = store.SeedEvent(EventStatus.OPEN);

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(Guid.NewGuid(), e.EventId)));

        Assert.Equal(0, store.RegistrationCountReads);
    }
}
