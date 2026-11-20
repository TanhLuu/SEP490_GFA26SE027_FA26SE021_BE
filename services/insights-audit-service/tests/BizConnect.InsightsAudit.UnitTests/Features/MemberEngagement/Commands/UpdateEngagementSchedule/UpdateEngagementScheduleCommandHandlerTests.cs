using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSchedule;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSchedule;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.UpdateEngagementSchedule;

public sealed class UpdateEngagementScheduleCommandHandlerTests
{
    // 2026-11-08 09:00 Vietnam time.
    private static readonly DateTimeOffset Now = new(2026, 11, 8, 2, 0, 0, TimeSpan.Zero);
    private readonly FakeScheduleStore store = new();

    private static EngagementScheduleSettings Daily(DateTimeOffset? lastRun, int hour = 2, int interval = 24, bool enabled = true) =>
        new() { Enabled = enabled, IntervalHours = interval, RunAtHour = hour, LastRunAt = lastRun, UpdatedAt = Now, Version = 1 };

    private sealed class FakeScheduleStore : IEngagementScheduleStore
    {
        public EngagementScheduleSettings Settings { get; } = Daily(null);
        public int Saves { get; private set; }
        public Task<EngagementScheduleSettings> GetAsync(CancellationToken ct) => Task.FromResult(Settings);
        public Task SaveAsync(EngagementScheduleSettings settings, CancellationToken ct) { Saves++; return Task.CompletedTask; }
        public Task MarkRunAsync(DateTimeOffset at, CancellationToken ct) { Settings.LastRunAt = at; return Task.CompletedTask; }
    }

    [Fact]
    public async Task SuperAdminChangesSchedule()
    {
        var admin = TestActor.SuperAdmin();
        var view = await new UpdateEngagementScheduleCommandHandler(admin, store, new FixedClock(Now)).Handle(new(new(true, 48, 3, 1)), default);
        Assert.Equal((48, 3, 2, admin.AccountId), (view.IntervalHours, view.RunAtHour, view.Version, view.UpdatedByAccountId));
        Assert.NotNull(view.NextRunAt);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task StaleVersionIsRefused()
    {
        store.Settings.Version = 2;
        await Expect.Failure(() => new UpdateEngagementScheduleCommandHandler(TestActor.SuperAdmin(), store, new FixedClock(Now)).Handle(new(new(true, 24, 2, 1)), default),
            409, "SCHEDULE_VERSION_CONFLICT");
        Assert.Equal(0, store.Saves);
    }
}
