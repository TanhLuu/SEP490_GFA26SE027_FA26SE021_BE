using System.Security.Claims;
using BizConnect.PlatformTenant.API.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class CurrentAccountTests
{
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public void AuthenticatedPrincipal_ExposesConfiguredClaims()
    {
        var currentAccount = CreateCurrentAccount(new ClaimsIdentity(
        [
            new Claim("sub", AccountId.ToString()),
            new Claim("role", "SUPER_ADMIN"),
            new Claim("permission", "tenant.read"),
            new Claim("tenant_id", TenantId.ToString())
        ], "Test"));

        Assert.True(currentAccount.IsAuthenticated);
        Assert.Equal(AccountId, currentAccount.AccountId);
        Assert.Equal(TenantId, currentAccount.TenantId);
        Assert.True(currentAccount.IsSuperAdmin);
        Assert.True(currentAccount.HasPermission("TENANT.READ"));
    }

    [Fact]
    public void UnauthenticatedPrincipal_DoesNotExposeIdentityClaims()
    {
        var currentAccount = CreateCurrentAccount(new ClaimsIdentity(
        [
            new Claim("sub", AccountId.ToString()),
            new Claim("role", "SUPER_ADMIN")
        ]));

        Assert.False(currentAccount.IsAuthenticated);
        Assert.Null(currentAccount.AccountId);
        Assert.Null(currentAccount.TenantId);
        Assert.Empty(currentAccount.Roles);
        Assert.Empty(currentAccount.Permissions);
        Assert.False(currentAccount.IsSuperAdmin);
    }

    [Fact]
    public void AuthenticatedPrincipalWithoutAccountId_ReturnsNullAccountId()
    {
        var currentAccount = CreateCurrentAccount(new ClaimsIdentity([], "Test"));

        Assert.True(currentAccount.IsAuthenticated);
        Assert.Null(currentAccount.AccountId);
    }

    private static HttpContextCurrentAccount CreateCurrentAccount(ClaimsIdentity identity)
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(identity)
        };
        var accessor = new HttpContextAccessor { HttpContext = httpContext };

        return new HttpContextCurrentAccount(
            accessor,
            Options.Create(new JwtOptions()));
    }
}
