using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvents;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries;

// FN-048-01 View and register for event
public sealed class GetEventsTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetEventsTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    [Fact, UnitCase("FN-048-01", "UTCID08", "N", Pre = "Valid stored state", Input = "GetEvents: returns Filtered Management Page",
        Return = "Returns Filtered Management Page", Exception = "None")]
    public async Task FN048_01_UTCID08_ReturnsFilteredManagementPage()
    {
        store.Events.Add(TestData.Event());
        store.Events.Add(TestData.Event(EventStatus.OPEN));

        var result = await new GetEventsQueryHandler(store, access).Handle(new(TestData.Tenant, new(1, 1), "OPEN"), default);

        Assert.Equal(EventStatus.OPEN, Assert.Single(result.Items).Status);
        Assert.Equal(1, result.TotalCount);
        Assert.Single(access.Calls);
    }
}
