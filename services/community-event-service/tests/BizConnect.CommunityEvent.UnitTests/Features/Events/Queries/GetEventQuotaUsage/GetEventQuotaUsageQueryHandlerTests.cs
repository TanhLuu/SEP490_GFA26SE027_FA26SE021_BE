using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventQuotaUsage;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries.GetEventQuotaUsage;

public sealed class GetEventQuotaUsageQueryHandlerTests
{
    private readonly EventsWorld w = new();

    private Task<EventQuotaUsage> Read() =>
        new GetEventQuotaUsageQueryHandler(w.Store, w.Boundary, w.Access, w.Clock).Handle(new(TestData.Tenant), default);

    [Fact]
    public async Task CountsEventsCreatedThisVietnamMonth()
    {
        w.Store.SeedEvent();
        w.Store.SeedEvent().CreatedAt = new DateTimeOffset(2026, 10, 31, 16, 59, 0, TimeSpan.Zero);

        var usage = await Read();

        Assert.Equal(("EVENTS_PER_MONTH", 1L, 10m), (usage.Code, usage.UsageValue, usage.LimitValue));
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.FromHours(7)), usage.PeriodStart);
        Assert.Equal(CommunityPermissions.EVENT_READ, Assert.Single(w.Access.Calls).Permission);
    }

    [Fact]
    public async Task UnlimitedPackageHasNoLimit()
    {
        w.Boundary.Limit = null;

        Assert.Null((await Read()).LimitValue);
    }

    [Fact]
    public Task MemberWithoutEventReadIsRefused()
    {
        w.Access.Failure = new ForbiddenException();
        return Assert.ThrowsAsync<ForbiddenException>(Read);
    }
}
