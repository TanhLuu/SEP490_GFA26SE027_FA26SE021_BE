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
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.InsightsAudit.IntegrationTests.Features.MemberEngagement;

[Collection(TestCollection.Name)]
[Trait("Flow", "MF06")]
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
        client = sources.Host(factory).CreateClient();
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
}
