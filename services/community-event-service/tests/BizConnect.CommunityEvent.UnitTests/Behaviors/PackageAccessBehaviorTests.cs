using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Behaviors;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvents;

namespace BizConnect.CommunityEvent.UnitTests.Behaviors;

// FN-047-01 Create and update event
public sealed class PackageAccessBehaviorTests
{

    [Fact, UnitCase("FN-047-01", "UTCID01", "A", Pre = "Valid stored state", Input = "PackageAccessBehavior: stops When Package Rejects Request",
        Return = "No result; mutation is rejected", Exception = "ForbiddenException")]
    public async Task FN047_01_UTCID01_StopsWhenPackageRejectsRequest()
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

    [Fact, UnitCase("FN-047-01", "UTCID02", "N", Pre = "Valid stored state", Input = "PackageAccessBehavior: invokes Next For Allowed Tenant",
        Return = "Invokes Next For Allowed Tenant", Exception = "None")]
    public async Task FN047_01_UTCID02_InvokesNextForAllowedTenant()
    {
        var policy = new PackagePolicy();
        var expected = new PageResult<EventSummary>([], 0, 1, 20);
        var h = new PackageAccessBehavior<GetEventsQuery, PageResult<EventSummary>>(new TestActor(), policy);

        var actual = await h.Handle(new(TestData.Tenant, new()), token => Task.FromResult(expected), default);

        Assert.Same(expected, actual);
        Assert.Equal(TestData.Tenant, Assert.Single(policy.Calls).Tenant);
    }
}
