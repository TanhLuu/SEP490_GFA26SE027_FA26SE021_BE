using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSchedule;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSchedule;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement;

// FN-058-06 Configure the evaluation schedule
public sealed class EngagementScheduleTests
{
    // 2026-11-08 09:00 Vietnam time.
    private static readonly DateTimeOffset Now = new(2026, 11, 8, 2, 0, 0, TimeSpan.Zero);
    private readonly FakeScheduleStore store = new();

    private static EngagementScheduleSettings Daily(DateTimeOffset? lastRun, int hour = 2, int interval = 24, bool enabled = true) =>
        new() { Enabled = enabled, IntervalHours = interval, RunAtHour = hour, LastRunAt = lastRun, UpdatedAt = Now, Version = 1 };

    [Fact, UnitCase("FN-058-06", "UTCID03", "B", Pre = "Daily at 22:00 (VN), already ran today at 08:00",
        Input = "now 09:00", Return = "Next run tomorrow 22:00, not due")]
    public void FN058_06_UTCID03_AlreadyRanTodayWaitsForTomorrow()
    {
        var settings = Daily(new DateTimeOffset(2026, 11, 8, 8, 0, 0, TimeSpan.FromHours(7)), hour: 22);
        Assert.Equal(new DateTimeOffset(2026, 11, 9, 22, 0, 0, TimeSpan.FromHours(7)), EngagementScheduleRules.NextRunAt(settings, Now));
        Assert.False(EngagementScheduleRules.IsDue(settings, Now));
    }

    [Fact, UnitCase("FN-058-06", "UTCID01", "N", Pre = "Super Admin; schedule version 1", Input = "every 48 hours at 03:00, version 1",
        Return = "Saved as version 2 with the author; view shows next run")]
    public async Task FN058_06_UTCID01_SuperAdminChangesSchedule()
    {
        var admin = TestActor.SuperAdmin();
        var view = await new UpdateEngagementScheduleCommandHandler(admin, store, new FixedClock(Now)).Handle(new(new(true, 48, 3, 1)), default);
        Assert.Equal((48, 3, 2, admin.AccountId), (view.IntervalHours, view.RunAtHour, view.Version, view.UpdatedByAccountId));
        Assert.NotNull(view.NextRunAt);
        Assert.Equal(1, store.Saves);
    }

    [Fact, UnitCase("FN-058-06", "UTCID02", "A", Pre = "Super Admin; schedule already changed to version 2", Input = "change with version 1",
        Return = "Nothing saved", Exception = "InsightsFailure 409 SCHEDULE_VERSION_CONFLICT")]
    public async Task FN058_06_UTCID02_StaleVersionIsRefused()
    {
        store.Settings.Version = 2;
        await Expect.Failure(() => new UpdateEngagementScheduleCommandHandler(TestActor.SuperAdmin(), store, new FixedClock(Now)).Handle(new(new(true, 24, 2, 1)), default),
            409, "SCHEDULE_VERSION_CONFLICT");
        Assert.Equal(0, store.Saves);
    }

    private sealed class FakeScheduleStore : IEngagementScheduleStore
    {
        public EngagementScheduleSettings Settings { get; } = Daily(null);
        public int Saves { get; private set; }
        public Task<EngagementScheduleSettings> GetAsync(CancellationToken ct) => Task.FromResult(Settings);
        public Task SaveAsync(EngagementScheduleSettings settings, CancellationToken ct) { Saves++; return Task.CompletedTask; }
        public Task MarkRunAsync(DateTimeOffset at, CancellationToken ct) { Settings.LastRunAt = at; return Task.CompletedTask; }
    }
}
