using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvent;
using BizConnect.CommunityEvent.Application.Features.Events;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries;

// FN-048-01 View and register for event
public sealed class GetEventTests
{
    private readonly EventStore store = new();
    private readonly EventBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetEventTests() { requests.Returns(false); requests.Returns(boundary.Participant); }

    private Task<EventDto> Read(GetEventQuery request, CancellationToken ct = default) =>
        new GetEventQueryHandler(requests, store, access).Handle(request, ct);

    [Fact, UnitCase("FN-048-01", "UTCID07", "N", Pre = "Valid stored state", Input = "GetEvent: returns Management Draft",
        Return = "Returns Management Draft", Exception = "None")]
    public async Task FN048_01_UTCID07_ReturnsManagementDraft()
    {
        var e = store.SeedEvent();

        var result = await Read(new(TestData.Tenant, e.EventId));

        Assert.Equal(e.EventId, result.EventId);
        Assert.Empty(requests.Calls);
    }
}
