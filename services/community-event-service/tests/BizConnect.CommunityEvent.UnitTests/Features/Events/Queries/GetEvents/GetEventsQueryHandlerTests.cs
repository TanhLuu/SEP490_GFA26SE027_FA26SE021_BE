using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries.GetEvents;

public sealed class GetEventsQueryHandlerTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetEventsQueryHandlerTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    [Fact]
    public async Task ReturnsFilteredManagementPage()
    {
        store.Events.Add(TestData.Event());
        store.Events.Add(TestData.Event(EventStatus.OPEN));

        var result = await new GetEventsQueryHandler(store, access).Handle(new(TestData.Tenant, new(1, 1), "OPEN"), default);

        Assert.Equal(EventStatus.OPEN, Assert.Single(result.Items).Status);
        Assert.Equal(1, result.TotalCount);
        Assert.Single(access.Calls);
    }
}
