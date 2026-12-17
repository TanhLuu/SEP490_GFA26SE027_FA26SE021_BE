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
        new GetEventQueryHandler(requests, store, access, store, new TestClock()).Handle(request, ct);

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

    [Theory]
    [InlineData(null, true)]
    [InlineData(EventRegistrationStatus.WAITLISTED, true)]
    [InlineData(EventRegistrationStatus.CONFIRMED, false)]
    public async Task TheJoiningLinkIsShownOnlyToAConfirmedRegistration(EventRegistrationStatus? status, bool hidden)
    {
        access.Failure = new ForbiddenException();
        var e = store.SeedEvent(EventStatus.OPEN);
        e.EventFormat = EventFormat.ONLINE;
        e.VenueName = e.AddressText = null;
        e.OnlineUrl = "https://meet.example.com/hoi-thao";
        if (status is { } s)
            store.SeedRegistration(e).Status = s;

        var result = await Read(new(TestData.Tenant, e.EventId));

        Assert.Equal((hidden, hidden ? null : "https://meet.example.com/hoi-thao"), (result.OnlineUrlHidden, result.OnlineUrl));
    }

    [Theory]
    [InlineData(EventStatus.CLOSED)]
    [InlineData(EventStatus.CANCELLED)]
    [InlineData(EventStatus.CANCELLING)]
    [InlineData(EventStatus.COMPLETED)]
    public async Task ConfirmedParticipantCannotReadEndedOrCancelledMeetingLink(EventStatus status)
    {
        access.Failure = new ForbiddenException();
        var e = store.SeedEvent(EventStatus.OPEN);
        store.SeedRegistration(e).Status = EventRegistrationStatus.CONFIRMED;
        e.Status = status;
        e.EventFormat = EventFormat.ONLINE;
        e.VenueName = e.AddressText = null;
        e.OnlineUrl = "https://meet.example.org/private";
        if (status == EventStatus.CLOSED) e.EndsAt = TestData.Now;
        var result = await Read(new(TestData.Tenant, e.EventId));
        Assert.Equal(EventFormat.ONLINE, result.EventFormat);
        Assert.Null(result.OnlineUrl);
        Assert.False(result.OnlineUrlHidden);
    }
}
