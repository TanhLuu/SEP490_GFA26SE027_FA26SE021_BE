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

    [Fact]
    public async Task ProtectedSystemEndpoint_AcceptsCompatibleJwt()
    {
        await using var factory = new PlatformTenantWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient();

        using var response = await client.GetAsync("/api/system/info");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
