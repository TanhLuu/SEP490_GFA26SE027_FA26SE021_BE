using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Common;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Features.Authentication;
public sealed class AuthenticationTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact, Trait("Flow", "Auth")]
    public async Task FiveWrongPasswords_PersistLockout_AndUnlockAfterFifteenMinutes()
    {
        var account = await SeedAccountAsync();
        for (var i = 0; i < 5; i++)
        { using var wrong = await LoginAsync(account, "WrongPassword1!"); Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode); }
        using var denied = await LoginAsync(account);
        await AssertErrorAsync(denied, HttpStatusCode.Locked, "ACCOUNT_TEMPORARILY_LOCKED");
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
            var state = await db.AccountSecurityStates.SingleAsync();
            Assert.Equal(5, state.FailedLoginCount);
            Assert.Equal(Factory.Clock.GetUtcNow().ToUnixTimeSeconds() + 900, state.LockedUntil!.Value.ToUnixTimeSeconds());
            Assert.Empty(await db.Sessions.ToListAsync());
        }
        Factory.Clock.Advance(TimeSpan.FromMinutes(15));
        using var allowed = await LoginAsync(account);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }
    [Fact, Trait("Flow", "Auth")]
    public async Task UnverifiedEmail_IsRejectedWithoutSession()
    {
        var account = await SeedAccountAsync(false);
        using var response = await LoginAsync(account);
        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "EMAIL_VERIFICATION_REQUIRED");
        using var scope = Factory.Services.CreateScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<IAMDbContext>().Sessions.ToListAsync());
    }
    [Fact, Trait("Flow", "Auth")]
    public async Task AdministrationAccount_IsRefusedOnBusinessMobileBeforeMfa()
    {
        var account = await SeedAccountAsync();
        await AssignAsync(account, Guid.NewGuid(), true);
        using var response = await LoginAsync(account, channel: "BUSINESS_MOBILE");
        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "WEB_ONLY_ACCOUNT");
        using var scope = Factory.Services.CreateScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<IAMDbContext>().Sessions.ToListAsync());
    }
    [Fact, Trait("Flow", "Auth")]
    public async Task CustomStaff_ReceivesEnrollmentChallengeWithoutRefreshToken()
    {
        var account = await SeedAccountAsync();
        await AssignAsync(account, Guid.NewGuid(), true);
        using var response = await LoginAsync(account);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("MFA_ENROLLMENT_REQUIRED", json.RootElement.GetProperty("authenticationStatus").GetString());
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        Assert.Single(await db.Sessions.ToListAsync());
        Assert.Empty(await db.RefreshTokens.ToListAsync());
    }
    [Fact, Trait("Flow", "Auth")]
    public async Task ReusedRefreshToken_RevokesSessionAndDescendants()
    {
        var account = await SeedAccountAsync();
        using var login = await LoginAsync(account);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var parent = (await login.Content.ReadFromJsonAsync<TokenPair>())!;
        using var rotated = await Client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = parent.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var child = (await rotated.Content.ReadFromJsonAsync<TokenPair>())!;
        using var replay = await Client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = parent.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        using var childDenied = await Client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = child.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, childDenied.StatusCode);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        Assert.All(await db.RefreshTokens.ToListAsync(), token => Assert.NotNull(token.RevokedAt));
        Assert.NotNull((await db.Sessions.SingleAsync()).RevokedAt);
        Client.DefaultRequestHeaders.Authorization = new("Bearer", child.AccessToken);
        using var protectedResponse = await Client.PostAsJsonAsync("/api/auth/logout", new {});
        Assert.Equal(HttpStatusCode.Unauthorized, protectedResponse.StatusCode);
    }
    [Fact]
    public async Task SupportRecipients_RejectTheTenantAccessScope()
    {
        var tenant = Guid.NewGuid();
        Client.DefaultRequestHeaders.Authorization = new("Bearer", PlatformToken("iam.tenant-access.manage", tenant));
        using var response = await Client.GetAsync($"/api/internal/platform-tenant/support-recipients?side=AA&tenantId={tenant}");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private string PlatformToken(string scope, Guid tenant)
    {
        var now = DateTimeOffset.UtcNow;
        var token = new JwtSecurityToken("integration-platform", "iam-service",
            new[] { new Claim("sub", "platform-tenant-service"), new Claim("service", "platform-tenant-service"),
                new Claim("scope", scope), new Claim("tenant_id", tenant.ToString("D")),
                new Claim("jti", Guid.NewGuid().ToString()), new Claim("iat", now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64) },
            now.UtcDateTime, now.AddMinutes(2).UtcDateTime, new SigningCredentials(Factory.Keys.PrivateKey, SecurityAlgorithms.RsaSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    [Fact]
    public async Task SupportRecipients_IncludeAdminAndAuthorizedStaff_ExcludeForeignOrUnprivilegedStaff()
    {
        var tenant = Guid.NewGuid();
        var admin = await SeedAccountAsync(); await AssignAsync(admin, tenant, false);
        var allowed = await SeedAccountAsync(); await AssignAsync(allowed, tenant, true, true);
        var denied = await SeedAccountAsync(); await AssignAsync(denied, tenant, true);
        var foreign = await SeedAccountAsync(); await AssignAsync(foreign, Guid.NewGuid(), true, true);
        Client.DefaultRequestHeaders.Authorization = new("Bearer", PlatformToken("iam.support-recipients.read", tenant));
        using var response = await Client.GetAsync($"/api/internal/platform-tenant/support-recipients?side=AA&tenantId={tenant}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var ids = json.RootElement.GetProperty("accountIds").EnumerateArray().Select(x => x.GetGuid()).ToArray();
        Assert.Equal(2, ids.Length);
        Assert.Contains(admin.AccountId, ids); Assert.Contains(allowed.AccountId, ids);
        Assert.DoesNotContain(denied.AccountId, ids); Assert.DoesNotContain(foreign.AccountId, ids);
    }
}
