using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetAvailableEvents;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries;

// FN-048-01 View and register for events
public sealed class GetAvailableEventsTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestRequests requests = new();
    public GetAvailableEventsTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    [Fact, UnitCase("FN-048-01", "UTCID02", "N", Pre = "One OPEN event", Input = "Member lists available events, view 'upcoming'",
        Return = "Event listed; verified participant and view passed to the store", Exception = "None")]
    public async Task FN048_01_UTCID02_ForwardsVerifiedParticipantAndView()
    {
        store.Events.Add(TestData.Event(EventStatus.OPEN));

        var result = await new GetAvailableEventsQueryHandler(requests, store).Handle(new(TestData.Tenant, new(), "upcoming"), default);

        Assert.Single(result.Items);
        Assert.Same(boundary.Participant, store.LastParticipant);
        Assert.Equal("upcoming", store.LastView);
    }
}
