using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.IntegrationTests.Fixtures;
using Xunit;

namespace BizConnect.InsightsAudit.IntegrationTests.Features.MemberEngagement;

/// <summary>The one schedule that decides when the members of every association are classified.</summary>
[Collection(TestCollection.Name)]
[Trait("Flow", "MF06")]
public sealed class EngagementScheduleTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string Route = "/api/admin/insights/engagement-schedule";
    private IntegrationWebApplicationFactory factory = null!;
    private HttpClient client = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        factory = new(fixture);
        client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.AccessToken());
    }

    public async Task DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task OnlyTheSuperAdminChangesTheSchedule()
    {
        await RefusedAsync(new EngagementScheduleChange(true, 24, 6, 1), HttpStatusCode.Forbidden, "FORBIDDEN");

        factory.Iam.SuperAdmin = true;
        var current = (await client.GetFromJsonAsync<EngagementScheduleView>(Route))!;
        using var response = await client.PutAsJsonAsync(Route, new EngagementScheduleChange(true, 24, 6, current.Version));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());

        var saved = (await client.GetFromJsonAsync<EngagementScheduleView>(Route))!;
        Assert.Equal((true, 24, 6, current.Version + 1), (saved.Enabled, saved.IntervalHours, saved.RunAtHour, saved.Version));
        Assert.NotNull(saved.NextRunAt);
    }

    [Fact]
    public async Task InvalidOrOutdatedChanges_LeaveTheScheduleAsItWas()
    {
        factory.Iam.SuperAdmin = true;
        var current = (await client.GetFromJsonAsync<EngagementScheduleView>(Route))!;

        await RefusedAsync(new(true, current.IntervalHours, 24, current.Version), HttpStatusCode.BadRequest, "INVALID_SCHEDULE");
        await RefusedAsync(new(false, current.IntervalHours, current.RunAtHour, current.Version - 1), HttpStatusCode.Conflict, "SCHEDULE_VERSION_CONFLICT");

        var after = (await client.GetFromJsonAsync<EngagementScheduleView>(Route))!;
        Assert.Equal((current.Enabled, current.IntervalHours, current.RunAtHour, current.Version), (after.Enabled, after.IntervalHours, after.RunAtHour, after.Version));
    }

    private async Task RefusedAsync(EngagementScheduleChange change, HttpStatusCode status, string code)
    {
        using var response = await client.PutAsJsonAsync(Route, change);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, body);
        Assert.Equal(code, JsonSerializer.Deserialize<JsonElement>(body).GetProperty("code").GetString());
    }
}
