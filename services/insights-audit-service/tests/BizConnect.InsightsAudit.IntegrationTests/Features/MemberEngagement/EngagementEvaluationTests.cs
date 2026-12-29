using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using BizConnect.InsightsAudit.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BizConnect.InsightsAudit.IntegrationTests.Features.MemberEngagement;

[Collection(TestCollection.Name)]
public sealed class EngagementEvaluationTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly TestClock clock = new();
    private IntegrationWebApplicationFactory factory = null!;
    private TestSources sources = null!;
    private HttpClient client = null!;
    private string Route => $"/api/insights/tenants/{factory.Iam.Tenant}/engagement";

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        factory = new(fixture);
        sources = new(factory.Iam.Tenant, clock);
        client = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            services.RemoveAll<IEngagementTenantMembers>();
            services.AddSingleton<IEngagementTenantMembers>(sources);
            services.RemoveAll<IEngagementAssessmentFacts>();
            services.AddSingleton<IEngagementAssessmentFacts>(sources);
            services.RemoveAll<IEngagementClassifier>();
            services.AddSingleton<IEngagementClassifier>(sources);
            services.RemoveAll<IEngagementAlerts>();
            services.AddSingleton<IEngagementAlerts>(sources);
        })).CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.AccessToken());
    }

    public async Task DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task ScheduledRun_FindsEveryAssociationOfTheAuditLogOnce()
    {
        var other = Guid.NewGuid();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InsightsAuditDbContext>();
        // Two records of one association, one of another, and one platform-wide record that names no association.
        foreach (var tenant in new Guid?[] { factory.Iam.Tenant, factory.Iam.Tenant, other, null })
            db.AuditEvents.Add(new AuditEvent
            {
                AuditEventId = Guid.NewGuid(), TenantId = tenant, Category = AuditCategory.ADMIN, Action = "Tenant_ACTIVE",
                ActorType = AuditActorType.SYSTEM, ResourceType = "Tenant", ResourceId = tenant, Result = "SUCCESS",
                OccurredAt = clock.GetUtcNow(), IngestedAt = clock.GetUtcNow()
            });
        await db.SaveChangesAsync();

        var known = await scope.ServiceProvider.GetRequiredService<IEngagementFlagStore>().KnownTenantsAsync(CancellationToken.None);

        Assert.Equal(new[] { factory.Iam.Tenant, other }.Order(), known.Order());
    }

    [Fact]
    public async Task FourMemberCasesPersistAndTheManualRerunHonorsCooldown()
    {
        var active = sources.Add(5);
        var quiet = sources.Add(0, previous: 5);
        var unavailable = sources.Add(null);
        var renewed = sources.Add(0, renewed: true);

        var result = await EvaluateAsync();
        var page = await DashboardAsync();
        var flags = page.Items.ToDictionary(row => row.CompanyId, row => Assert.IsType<EngagementFlagView>(row.Flag));

        Assert.Equal((4, 1, 1, 0), (result.Members, result.NeedsAttention, result.InsufficientData, result.Skipped));
        Assert.Equal((EngagementClassification.NORMAL, 0.12), (flags[active].Classification, flags[active].Probability));
        Assert.Equal((EngagementClassification.NEEDS_ATTENTION, 0.81), (flags[quiet].Classification, flags[quiet].Probability));
        Assert.Single(flags[quiet].Activities, activity => activity.Current == 0 && activity.Previous == 5);
        Assert.Equal(EngagementClassification.INSUFFICIENT_DATA, flags[unavailable].Classification);
        Assert.Null(flags[unavailable].Probability);
        Assert.Equal(EngagementFlagRules.NoApplicableActivity, Assert.Single(flags[unavailable].Reasons).Code);
        Assert.True(flags[renewed].AlreadyRenewed);
        Assert.Null(flags[renewed].Probability);
        Assert.Equal(EngagementFlagRules.AlreadyRenewed, Assert.Single(flags[renewed].Reasons).Code);
        Assert.Equal(new[] { active, quiet }, sources.Classified);
        Assert.Equal(result.ModelVersion, page.Model!.ModelVersion);
        Assert.Equal(1, sources.AlertsSent);

        clock.Now = clock.Now.AddMinutes(9);
        await ExpectErrorAsync(HttpStatusCode.TooManyRequests, "ENGAGEMENT_EVALUATION_TOO_SOON");
        Assert.Equal(result.EvaluatedAt, (await DashboardAsync()).Summary!.LastEvaluatedAt);
    }

    [Fact]
    public async Task PartialAndTotalSourceFailuresPreserveScoresAndAllowRecovery()
    {
        var active = sources.Add(5);
        var quiet = sources.Add(0, previous: 5);
        var initial = await EvaluateAsync();

        clock.Now = clock.Now.AddMinutes(10);
        sources.Unavailable.Add(quiet);
        var partial = await EvaluateAsync();
        var page = await DashboardAsync();

        Assert.Equal(1, partial.Skipped);
        Assert.Equal(partial.EvaluatedAt, page.Summary!.LastEvaluatedAt);
        var retained = Assert.IsType<EngagementFlagView>(page.Items.Single(row => row.CompanyId == quiet).Flag);
        Assert.Equal(initial.EvaluatedAt, retained.EvaluatedAt);
        Assert.Equal(0.81, retained.Probability);
        Assert.Equal(partial.EvaluatedAt, page.Items.Single(row => row.CompanyId == active).Flag!.EvaluatedAt);

        clock.Now = clock.Now.AddMinutes(10);
        sources.Unavailable.Add(active);
        await ExpectErrorAsync(HttpStatusCode.ServiceUnavailable, "SOURCE_UNAVAILABLE");
        page = await DashboardAsync();
        Assert.Equal(partial.EvaluatedAt, page.Summary!.LastEvaluatedAt);
        Assert.Equal(retained.EvaluatedAt, page.Items.Single(row => row.CompanyId == quiet).Flag!.EvaluatedAt);

        sources.Unavailable.Clear();
        var recovered = await EvaluateAsync();
        Assert.Equal(0, recovered.Skipped);
        Assert.All((await DashboardAsync()).Items, row => Assert.Equal(recovered.EvaluatedAt, row.Flag!.EvaluatedAt));
        Assert.Equal(1, sources.AlertsSent);
    }

    [Fact]
    public async Task RefreshingOneMemberChangesOnlyThatMemberAndKeepsTheReevaluationCooldown()
    {
        var quiet = sources.Add(0, previous: 5);
        var active = sources.Add(5);
        var initial = await EvaluateAsync();

        clock.Now = clock.Now.AddMinutes(1);
        sources.SetCurrent(quiet, 3);
        var refreshed = await RefreshAsync($"/{quiet}/refresh");
        var page = await DashboardAsync();

        Assert.True(refreshed.Refreshed);
        var member = page.Items.Single(row => row.CompanyId == quiet).Flag!;
        Assert.Equal((EngagementClassification.NORMAL, clock.Now), (member.Classification, member.EvaluatedAt));
        Assert.Equal(initial.EvaluatedAt, page.Items.Single(row => row.CompanyId == active).Flag!.EvaluatedAt);
        Assert.Equal(initial.EvaluatedAt, page.Summary!.LastEvaluatedAt);
        Assert.Equal(0, page.Summary.NeedsAttention);
        Assert.False((await RefreshAsync($"/{quiet}/refresh")).Refreshed);
        await ExpectErrorAsync(HttpStatusCode.TooManyRequests, "ENGAGEMENT_EVALUATION_TOO_SOON");

        clock.Now = clock.Now.AddMinutes(10);
        var rerun = await EvaluateAsync();
        Assert.All((await DashboardAsync()).Items, row => Assert.Equal(rerun.EvaluatedAt, row.Flag!.EvaluatedAt));
    }

    [Fact]
    public async Task AMemberRefreshedOnANewDayDoesNotBlockThatDaysEvaluation()
    {
        var quiet = sources.Add(0, previous: 5);
        sources.Add(5);
        await EvaluateAsync();

        clock.Now = clock.Now.AddDays(1);
        sources.SetCurrent(quiet, 2);
        Assert.True((await RefreshAsync($"/{quiet}/refresh")).Refreshed);
        var rerun = await EvaluateAsync();

        var page = await DashboardAsync();
        Assert.All(page.Items, row => Assert.Equal(rerun.EvaluatedAt, row.Flag!.EvaluatedAt));
        Assert.Equal(EngagementClassification.NORMAL, page.Items.Single(row => row.CompanyId == quiet).Flag!.Classification);
    }

    private async Task<EngagementRefreshResult> RefreshAsync(string path)
    {
        using var response = await client.PostAsync(Route + path, null);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return Assert.IsType<EngagementRefreshResult>(await response.Content.ReadFromJsonAsync<EngagementRefreshResult>(Json));
    }

    private async Task<EngagementEvaluationResult> EvaluateAsync()
    {
        using var response = await client.PostAsync(Route + "/evaluations", null);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return Assert.IsType<EngagementEvaluationResult>(await response.Content.ReadFromJsonAsync<EngagementEvaluationResult>(Json));
    }

    private async Task<EngagementDashboardPage> DashboardAsync() =>
        Assert.IsType<EngagementDashboardPage>(await client.GetFromJsonAsync<EngagementDashboardPage>(Route, Json));

    private async Task ExpectErrorAsync(HttpStatusCode status, string code)
    {
        using var response = await client.PostAsync(Route + "/evaluations", null);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, body);
        using var json = JsonDocument.Parse(body);
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 8, 3, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class TestSources(Guid tenant, TestClock clock)
        : IEngagementTenantMembers, IEngagementAssessmentFacts, IEngagementClassifier, IEngagementAlerts
    {
        private readonly Dictionary<Guid, (EngagementMember Member, int? Current, int Previous, bool Renewed)> members = [];
        public HashSet<Guid> Unavailable { get; } = [];
        public List<Guid> Classified { get; } = [];
        public int AlertsSent { get; private set; }

        public void SetCurrent(Guid company, int current) => members[company] = members[company] with { Current = current };

        public Guid Add(int? current, int previous = 0, bool renewed = false)
        {
            var id = Guid.NewGuid();
            members.Add(id, (new(tenant, id, Guid.NewGuid(), $"Member {members.Count + 1}"), current, previous, renewed));
            return id;
        }

        public Task<IReadOnlyList<EngagementMember>> InTenantAsync(Guid tenantId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EngagementMember>>(members.Values.Select(row => row.Member).ToArray());

        public Task<MemberAssessmentFacts> ReadAsync(Guid tenantId, Guid company, bool financialRead, Guid correlation, CancellationToken ct, DateTimeOffset? windowEnd = null)
        {
            if (Unavailable.Contains(company)) throw new InsightsFailure(InsightsFailureKind.Unavailable, "SOURCE_UNAVAILABLE");
            var (member, current, previous, renewed) = members[company];
            var end = windowEnd ?? clock.Now;
            var activities = MemberAssessmentContract.Codes.Select(code => code == "EVENTS_ATTENDED"
                ? new MemberActivity(code, windowEnd is null ? current ?? 0 : previous, current is null ? 0 : 10, current is not null)
                : new MemberActivity(code, 0, 0, false)).ToArray();
            return Task.FromResult(new MemberAssessmentFacts(tenantId, company, member.MembershipId, member.CompanyName,
                [], end.AddDays(-30), end, clock.Now.AddDays(10), renewed, null, false, null, null,
                activities));
        }

        public Task<ClassificationBatch> ClassifyAsync(Guid tenantId, IReadOnlyList<MemberSignals> signals, CancellationToken ct)
        {
            Classified.AddRange(signals.Select(signal => signal.CompanyId));
            var model = new EngagementModelView("renewal-test", 0.5, true, clock.Now, 600, new Dictionary<string, double>());
            var rows = signals.Select(signal => signal.CurrentTotal == 0
                ? new ClassifiedMember(signal.CompanyId, EngagementClassification.NEEDS_ATTENTION, 0.81, [new("activity_change", "RAISES", 0.4)])
                : new ClassifiedMember(signal.CompanyId, EngagementClassification.NORMAL, 0.12, [new("events_attended", "LOWERS", -0.5)]));
            return Task.FromResult(new ClassificationBatch(model, rows.ToArray()));
        }

        public Task NotifyAsync(Guid tenantId, DateOnly period, IReadOnlyList<string> companyNames, int count, CancellationToken ct)
        {
            AlertsSent += count;
            return Task.CompletedTask;
        }
    }
}
