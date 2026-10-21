using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class RetiredPlanningTests
{
    [Theory]
    [InlineData("proposals")]
    [InlineData("confirm")]
    public async Task RemovedPlanningEntryPointsCannotCreateEvents(string action)
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var response = await admin.PostAsJsonAsync($"/api/tenants/{host.Tenant}/event-planning/{action}", new { });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await using var db = host.NewDb();
        Assert.Empty(db.Events);
    }
}
