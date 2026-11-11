using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Behaviors;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvents;

namespace BizConnect.CommunityEvent.UnitTests.Behaviors;

// FN-047-01 Create and update events
public sealed class PackageAccessBehaviorTests
{

    [Fact, UnitCase("FN-047-01", "UTCID02", "A", Pre = "Association package does not include event creation", Input = "List events through the package gate",
        Return = "Request stopped before the handler runs; EVENT_CREATION was checked", Exception = "ForbiddenException")]
    public async Task FN047_01_UTCID02_StopsWhenPackageRejectsRequest()
    {
        var policy = new PackagePolicy
        {
            Failure = new ForbiddenException()
        };
        var reached = false;
        var h = new PackageAccessBehavior<GetEventsQuery, PageResult<EventSummary>>(new TestActor(), policy);

        await Assert.ThrowsAsync<ForbiddenException>(() => h.Handle(new(TestData.Tenant, new()), token =>
        {
            reached = true;
            return Task.FromResult(new PageResult<EventSummary>([], 0, 1, 20));
        }, default));
        Assert.False(reached);
        Assert.Equal("EVENT_CREATION", Assert.Single(policy.Calls).Code);
    }

}
