using System.Net;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class AuthenticationTests
{
    [Fact]
    [Trait("Category", "Critical")]
    public async Task ProtectedSystemEndpoint_RejectsUnauthenticatedRequest()
    {
        await using var factory = new PlatformTenantWebApplicationFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/system/info");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
