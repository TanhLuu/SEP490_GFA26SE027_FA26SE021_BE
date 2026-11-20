using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetAvailableEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries.GetAvailableEvents;

public sealed class GetAvailableEventsQueryHandlerTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestRequests requests = new();
    public GetAvailableEventsQueryHandlerTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    [Fact]
    public async Task ForwardsVerifiedParticipantAndView()
    {
        store.Events.Add(TestData.Event(EventStatus.OPEN));

        var result = await new GetAvailableEventsQueryHandler(requests, store).Handle(new(TestData.Tenant, new(), "upcoming"), default);

        Assert.Single(result.Items);
        Assert.Same(boundary.Participant, store.LastParticipant);
        Assert.Equal("upcoming", store.LastView);
    }
}
