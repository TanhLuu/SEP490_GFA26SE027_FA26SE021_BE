using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Common;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Features.Authentication;
public sealed class AuthenticationTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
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
    [Fact]
    public async Task UnverifiedEmail_IsRejectedWithoutSession()
    {
        var account = await SeedAccountAsync(false);
        using var response = await LoginAsync(account);
        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "EMAIL_VERIFICATION_REQUIRED");
        using var scope = Factory.Services.CreateScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<IAMDbContext>().Sessions.ToListAsync());
    }
    [Fact]
    public async Task AdministrationAccount_IsRefusedOnBusinessMobileBeforeMfa()
    {
        var account = await SeedAccountAsync();
        await AssignAsync(account, Guid.NewGuid(), true);
        using var response = await LoginAsync(account, channel: "BUSINESS_MOBILE");
        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "WEB_ONLY_ACCOUNT");
        using var scope = Factory.Services.CreateScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<IAMDbContext>().Sessions.ToListAsync());
    }
    [Fact]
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
    [Fact]
    public async Task ReusedRefreshToken_RevokesSessionAndDescendants()
    {
        var account = await SeedAccountAsync();
        using var login = await LoginAsync(account);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var parent = (await login.Content.ReadFromJsonAsync<TokenPair>())!;
        using var rotated = await RefreshAsync(parent);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var child = (await rotated.Content.ReadFromJsonAsync<TokenPair>())!;
        using var replay = await RefreshAsync(parent);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        using var childDenied = await RefreshAsync(child);
        Assert.Equal(HttpStatusCode.Unauthorized, childDenied.StatusCode);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        Assert.All(await db.RefreshTokens.ToListAsync(), token => Assert.NotNull(token.RevokedAt));
        Assert.NotNull((await db.Sessions.SingleAsync()).RevokedAt);
        Client.DefaultRequestHeaders.Authorization = new("Bearer", child.AccessToken);
        using var protectedResponse = await Client.PostAsJsonAsync("/api/auth/logout", new {});
        Assert.Equal(HttpStatusCode.Unauthorized, protectedResponse.StatusCode);
    }
    private Task<HttpResponseMessage> RefreshAsync(TokenPair pair) =>
        Client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = pair.RefreshToken });
}
