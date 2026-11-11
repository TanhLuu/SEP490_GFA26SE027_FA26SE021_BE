using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvents;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries;

// FN-048-01 View and register for events
public sealed class GetEventsTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetEventsTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    [Fact, UnitCase("FN-048-01", "UTCID05", "N", Pre = "One DRAFT and one OPEN event", Input = "Staff list events with status OPEN, page size 1",
        Return = "Only the OPEN event; total 1; permission checked once", Exception = "None")]
    public async Task FN048_01_UTCID05_ReturnsFilteredManagementPage()
    {
        store.Events.Add(TestData.Event());
        store.Events.Add(TestData.Event(EventStatus.OPEN));

        var result = await new GetEventsQueryHandler(store, access).Handle(new(TestData.Tenant, new(1, 1), "OPEN"), default);

        Assert.Equal(EventStatus.OPEN, Assert.Single(result.Items).Status);
        Assert.Equal(1, result.TotalCount);
        Assert.Single(access.Calls);
    }
}
