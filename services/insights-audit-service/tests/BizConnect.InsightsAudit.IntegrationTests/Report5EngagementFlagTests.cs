using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.InsightsAudit.IntegrationTests;

/// <summary>Synthetic association: 40 members classified a month ago and today, stored and read back on PostgreSQL.</summary>
public sealed class Report5EngagementFlagTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    private static readonly DateTimeOffset Today = new(2026, 11, 8, 3, 0, 0, TimeSpan.Zero);
    private sealed class Clock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }

    private static (EngagementEvaluation, MemberEngagementFlag[]) Run(Guid tenant, DateTimeOffset at, IReadOnlyList<Guid> companies, Func<int, bool> attention,
        int? daysToTermEnd = null)
    {
        var evaluation = new EngagementEvaluation { EvaluationId = Guid.NewGuid(), TenantId = tenant, PeriodDate = DateOnly.FromDateTime(at.UtcDateTime),
            EvaluatedAt = at, WindowStart = at.AddDays(-30), WindowEnd = at, ModelVersion = "renewal-synthetic", Algorithm = "logistic_regression",
            ModelJson = EngagementFlagJson.Write(new EngagementModelView("renewal-synthetic", "logistic_regression", 0.5, true, at, 1998,
                new Dictionary<string, double> { ["auc"] = 0.72 })), Members = companies.Count };
        var flags = companies.Select((company, i) =>
        {
            var quiet = attention(i);
            var features = new FlagFeatures(MemberAssessmentContract.Codes.Select(c => new FlagActivity(c, quiet ? 0 : 2, 1)).ToArray(), 4, daysToTermEnd ?? i % 50, false);
            return new MemberEngagementFlag { FlagId = Guid.NewGuid(), EvaluationId = evaluation.EvaluationId, TenantId = tenant, CompanyId = company,
                MembershipId = company, PeriodDate = evaluation.PeriodDate, EvaluatedAt = at,
                Classification = quiet ? EngagementClassification.NEEDS_ATTENTION : EngagementClassification.NORMAL, Probability = quiet ? 0.8m : 0.1m,
                FeaturesJson = EngagementFlagJson.Write(features), ReasonsJson = EngagementFlagJson.Write(new[] { new FlagReason("activity_change", "RAISES", "Hoạt động giảm.") }) };
        }).ToArray();
        evaluation.NeedsAttention = flags.Count(f => f.Classification == EngagementClassification.NEEDS_ATTENTION);
        return (evaluation, flags);
    }

    [Fact(DisplayName = "IT-INSIGHTS-004: Evaluations of 40 synthetic members are stored per day, rerun replaces the day, and the page filters and summarises them")]
    public async Task Engagement_flags_round_trip_on_postgres()
    {
        var tenant = Guid.NewGuid();
        var companies = Enumerable.Range(0, 40).Select(_ => Guid.NewGuid()).ToArray();
        await using (var db = fixture.Open())
        {
            var store = new EngagementFlagStore(db);
            var (old, oldFlags) = Run(tenant, Today.AddDays(-30), companies, i => i < 4);
            await store.SaveAsync(old, oldFlags, default);
            var (first, firstFlags) = Run(tenant, Today, companies, i => i < 5);
            await store.SaveAsync(first, firstFlags, default);
            // A rerun the same day replaces that day's evaluation and its flags.
            var (rerun, rerunFlags) = Run(tenant, Today.AddMinutes(15), companies, i => i < 7);
            await store.SaveAsync(rerun, rerunFlags, default);
            Assert.Equal(7, (await store.LatestAsync(tenant, default)).Values.Count(f => f.Classification == EngagementClassification.NEEDS_ATTENTION));
            Assert.Equal(rerun.EvaluationId, (await store.LastEvaluationAsync(tenant, default))!.EvaluationId);
        }
        await using (var db = fixture.Open())
        {
            Assert.Equal(2, await db.EngagementEvaluations.CountAsync(x => x.TenantId == tenant));
            Assert.Equal(80, await db.MemberEngagementFlags.CountAsync(x => x.TenantId == tenant));
            var reporting = new EngagementRiskStore(db, new Clock(Today.AddHours(1)));
            var roster = companies.Select(c => new EngagementMember(tenant, c, c)).ToArray();
            var page = await reporting.RisksAsync(tenant, 1, 20, roster, default, new(EngagementClassification.NEEDS_ATTENTION, EngagementSort.Attention));
            Assert.Equal(7, page.Total);
            Assert.All(page.Items, row => Assert.Equal(EngagementClassification.NEEDS_ATTENTION, row.Flag!.Classification));
            Assert.All(page.Items, row =>
            {
                Assert.Null(row.CompanyName);
                Assert.Empty(row.Industries);
                Assert.True(row.CanExplain);
            });
            Assert.Equal((40, 7, 4, 33), (page.Summary!.Members, page.Summary.NeedsAttention, page.Summary.NeedsAttentionPrevious, page.Summary.ActiveMembers));
            Assert.Equal(("renewal-synthetic", true), (page.Model!.ModelVersion, page.Model.Synthetic));
        }
    }

    [Fact(DisplayName = "IT-INSIGHTS-005: Engagement tables enforce classification rules and association row security")]
    public async Task Engagement_tables_have_constraints_and_row_security()
    {
        var tenant = Guid.NewGuid();
        await using var db = fixture.Open();
        var (evaluation, flags) = Run(tenant, Today, [Guid.NewGuid()], _ => false);
        flags[0].Classification = EngagementClassification.INSUFFICIENT_DATA; // with a probability: not allowed
        db.EngagementEvaluations.Add(evaluation); db.MemberEngagementFlags.AddRange(flags);
        await Report5Fixture.Reject(() => db.SaveChangesAsync(), Npgsql.PostgresErrorCodes.CheckViolation);
        await using var connection = new Npgsql.NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand("SELECT count(*) FROM pg_policies WHERE policyname = 'bizconnect_tenant_isolation' AND tablename IN ('engagement_evaluations','member_engagement_flags')", connection);
        Assert.Equal(2L, (long)(await command.ExecuteScalarAsync())!);
    }

    [Fact(DisplayName = "IT-INSIGHTS-006: The classification schedule is seeded daily at 02:00, saved with a version check and stamps its last run")]
    public async Task Engagement_schedule_is_seeded_and_versioned()
    {
        await using (var db = fixture.Open())
        {
            var seeded = await new EngagementScheduleStore(db).GetAsync(default);
            Assert.Equal((true, 24, 2), (seeded.Enabled, seeded.IntervalHours, seeded.RunAtHour));
        }
        await using var first = fixture.Open();
        await using var second = fixture.Open();
        var mine = await new EngagementScheduleStore(first).GetAsync(default);
        var theirs = await new EngagementScheduleStore(second).GetAsync(default);
        var version = mine.Version;
        BizConnect.InsightsAudit.Domain.Rules.EngagementScheduleRules.Change(mine, true, 12, 2, version, Guid.NewGuid(), Today);
        await new EngagementScheduleStore(first).SaveAsync(mine, default);
        BizConnect.InsightsAudit.Domain.Rules.EngagementScheduleRules.Change(theirs, false, 24, 5, version, Guid.NewGuid(), Today);
        var conflict = await Assert.ThrowsAsync<BizConnect.InsightsAudit.Domain.Rules.InsightsFailure>(() => new EngagementScheduleStore(second).SaveAsync(theirs, default));
        Assert.Equal((409, "SCHEDULE_VERSION_CONFLICT"), (conflict.Status, conflict.Code));
        await new EngagementScheduleStore(first).MarkRunAsync(Today, default);
        await using var check = fixture.Open();
        var stored = await check.EngagementSchedules.AsNoTracking().SingleAsync();
        Assert.Equal((12, version + 1, (DateTimeOffset?)Today), (stored.IntervalHours, stored.Version, stored.LastRunAt));
    }

    private sealed class SuperAdmin : BizConnect.InsightsAudit.Application.Common.ICurrentActor
    {
        public Guid? AccountId { get; } = Guid.NewGuid();
        public Guid? TenantId => null;
        public string? Role => "SUPER_ADMIN";
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }

    [Fact(DisplayName = "IT-INSIGHTS-007: Pooled training data comes only from associations that agreed, anonymised, from stored history")]
    public async Task Training_data_pools_only_consenting_associations()
    {
        var sharing = Guid.NewGuid(); var private_ = Guid.NewGuid();
        var end = DateOnly.FromDateTime(Today.UtcDateTime).AddDays(-60);
        await using (var db = fixture.Open())
        {
            var settings = new EngagementTenantSettingsStore(db);
            var mine = BizConnect.InsightsAudit.Domain.Rules.EngagementTenantRules.Default(sharing);
            BizConnect.InsightsAudit.Domain.Rules.EngagementTenantRules.Change(mine, true, 0.4m, 0, Guid.NewGuid(), Today);
            await settings.SaveAsync(mine, true, default);
            var flags = new EngagementFlagStore(db);
            foreach (var tenant in new[] { sharing, private_ })
            {
                var companies = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray();
                var before = Run(tenant, new DateTimeOffset(end.AddDays(-30).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), companies, i => i < 2, 30);
                await flags.SaveAsync(before.Item1, before.Item2, default);
                // Ten days after the end only half of the members are still there (renewed, term a year later); the others lapsed.
                var after = Run(tenant, new DateTimeOffset(end.AddDays(10).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), companies.Take(3).ToArray(), _ => false, 355);
                await flags.SaveAsync(after.Item1, after.Item2, default);
            }
        }
        await using (var db = fixture.Open())
        {
            var store = new EngagementFlagStore(db);
            var data = await new BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementTrainingData.GetEngagementTrainingDataQueryHandler(
                new SuperAdmin(), new EngagementTenantSettingsStore(db), store, new Clock(Today)).Handle(new(), default);
            Assert.Equal((6, 3, 1), (data.Rows, data.NonRenewals, data.Associations));
            Assert.DoesNotContain(sharing.ToString(), data.Csv);
            Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM pg_policies WHERE policyname = 'bizconnect_tenant_isolation' AND tablename = 'engagement_tenant_settings'").SingleAsync());
        }
    }
}
