using System.Security.Claims;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.API.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class AuthorizationPolicyTests
{
    [Fact]
    public async Task TenantPolicy_AllowsCustomIdentityButRequiresAuthentication()
    {
        using var provider = BuildProvider();
        var authorization = provider.GetRequiredService<IAuthorizationService>();
        Assert.True((await authorization.AuthorizeAsync(CreatePrincipal("CUSTOM_STAFF"), null,
            AuthorizationPolicies.TenantScopedOperator)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), null,
            AuthorizationPolicies.TenantScopedOperator)).Succeeded);
    }

    [Fact]
    public async Task SuperAdminPolicy_AcceptsSuperAdminRole()
    {
        using var provider = BuildProvider();
        var authorization = provider.GetRequiredService<IAuthorizationService>();
        var principal = CreatePrincipal("SUPER_ADMIN");

        var result = await authorization.AuthorizeAsync(
            principal,
            resource: null,
            AuthorizationPolicies.SuperAdminOnly);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task SuperAdminPolicy_RejectsOtherRole()
    {
        using var provider = BuildProvider();
        var authorization = provider.GetRequiredService<IAuthorizationService>();
        var principal = CreatePrincipal("TENANT_ADMIN");

        var result = await authorization.AuthorizeAsync(
            principal,
            resource: null,
            AuthorizationPolicies.SuperAdminOnly);

        Assert.False(result.Succeeded);
    }

    private static ClaimsPrincipal CreatePrincipal(string role) =>
        new(new ClaimsIdentity(
        [
            new Claim("sub", Guid.NewGuid().ToString()),
            new Claim("role", role)
        ],
        authenticationType: "Test",
        nameType: "sub",
        roleType: "role"));

    private static ServiceProvider BuildProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "BizConnect.IAM",
                ["Jwt:Audience"] = "BizConnect.PlatformTenant",
                ["Jwt:SigningKey"] = "unit-test-signing-key-with-at-least-32-bytes"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPlatformTenantAuthentication(configuration);

        return services.BuildServiceProvider();
    }
}
