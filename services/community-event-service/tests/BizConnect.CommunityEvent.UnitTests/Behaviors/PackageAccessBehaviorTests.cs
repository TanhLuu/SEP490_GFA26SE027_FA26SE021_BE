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
    [Theory]
    [InlineData("ASSOCIATION_ADMIN")]
    [InlineData("CUSTOM")]
    public async Task Suspended_staff_can_read_event_history_without_enabling_the_feature(string role)
    {
        var policy = new PackagePolicy { TenantStatus = "SUSPENDED", Failure = new ForbiddenException() };
        var behavior = new PackageAccessBehavior<GetEventsQuery, PageResult<EventSummary>>(new TestActor { Role = role }, policy);
        var reached = false;
        await behavior.Handle(new(TestData.Tenant, new()), _ =>
        {
            reached = true;
            return Task.FromResult(new PageResult<EventSummary>([], 0, 1, 20));
        }, default);
        Assert.True(reached);
        Assert.Empty(policy.Calls);
    }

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
