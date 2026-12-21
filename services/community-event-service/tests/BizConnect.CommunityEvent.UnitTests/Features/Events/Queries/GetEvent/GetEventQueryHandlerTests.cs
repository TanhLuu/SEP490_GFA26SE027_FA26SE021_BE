using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvent;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries.GetEvent;

/// <summary>The meeting link is restricted to confirmed participants while access remains valid.</summary>
[Trait("Scope", "Core")]
public sealed class GetEventQueryHandlerTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetEventQueryHandlerTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    private Task<EventDto> Read(GetEventQuery request, CancellationToken ct = default) =>
        new GetEventQueryHandler(requests, store, access, store, new TestClock()).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task ReturnsManagementDraft()
    {
        var e = store.SeedEvent();

        var result = await Read(new(TestData.Tenant, e.EventId));

        Assert.Equal(e.EventId, result.EventId);
        Assert.Equal((0, 0, 0), (result.RegisteredCount, result.PendingPaymentCount, result.WaitlistedCount));
        Assert.Empty(requests.Calls);
    }

    [Trait("Type", "N")]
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
}
