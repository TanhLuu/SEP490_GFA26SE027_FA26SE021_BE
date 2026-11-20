using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSchedule;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Queries.GetEngagementSchedule;

public sealed class GetEngagementScheduleQueryHandlerTests
{
    private sealed class Schedule(EngagementScheduleSettings settings) : IEngagementScheduleStore
    {
        public Task<EngagementScheduleSettings> GetAsync(CancellationToken ct) => Task.FromResult(settings);
        public Task SaveAsync(EngagementScheduleSettings changed, CancellationToken ct) => Task.CompletedTask;
        public Task MarkRunAsync(DateTimeOffset at, CancellationToken ct) => Task.CompletedTask;
    }

    private static Task<EngagementScheduleView> Get(TestActor actor, EngagementScheduleSettings settings) =>
        new GetEngagementScheduleQueryHandler(actor, new Schedule(settings), new FixedClock(TestData.T0)).Handle(new GetEngagementScheduleQuery(), default);

    [Fact]
    public async Task SuperAdminSeesScheduleAndNextRun()
    {
        var view = await Get(TestActor.SuperAdmin(), new EngagementScheduleSettings { Enabled = true, IntervalHours = 24, RunAtHour = 2, UpdatedAt = TestData.T0, Version = 3 });

        Assert.Equal((true, 24, 2, 3), (view.Enabled, view.IntervalHours, view.RunAtHour, view.Version));
        Assert.NotNull(view.NextRunAt);
    }

    [Fact]
    public async Task DisabledScheduleHasNoNextRun()
    {
        var view = await Get(TestActor.SuperAdmin(), new EngagementScheduleSettings { Enabled = false, IntervalHours = 24, RunAtHour = 2, UpdatedAt = TestData.T0 });

        Assert.Null(view.NextRunAt);
    }

    [Fact]
    public Task AssociationAdministratorIsRefused() =>
        Expect.Failure(() => Get(new TestActor(), new EngagementScheduleSettings { Enabled = true, IntervalHours = 24 }), 403, "FORBIDDEN");
}
