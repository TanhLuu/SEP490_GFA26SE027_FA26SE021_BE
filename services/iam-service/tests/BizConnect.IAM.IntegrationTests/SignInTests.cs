using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.Testing.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace BizConnect.IAM.IntegrationTests;

// Feature 6 "Accounts, sign-in and sessions" of the Test Report.
public sealed class SignInTests(IamDatabase database) : IClassFixture<IamDatabase>
{
    private const string Password = "Integration!9327";

    private static Account NewAccount(string email)
    {
        var now = DateTimeOffset.UtcNow;
        return new() { AccountId = Guid.NewGuid(), Email = email, DisplayName = "Kiểm thử", Status = AccountStatus.ACTIVE,
            CreationSource = AccountCreationSource.SELF_REGISTRATION, EmailVerifiedAt = now, CreatedAt = now, UpdatedAt = now, StatusChangedAt = now };
    }

    private async Task<TokenPair> Login(ServiceHost api, HttpClient client)
    {
        using var scope = api.Services.CreateScope();
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var account = NewAccount(Guid.NewGuid().ToString("N") + "@example.test");
        await using (var db = database.Open())
        {
            db.AddRange(account,
                new PasswordCredential { AccountId = account.AccountId, PasswordHash = passwords.HashPassword(Password), Algorithm = passwords.Algorithm, PasswordChangedAt = DateTimeOffset.UtcNow },
                new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        using var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = account.Email, Password = Password });
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Login: {(int)response.StatusCode}; errors: {string.Join(";", api.Errors.Select(x => x.Message))}");
        var pair = await response.Content.ReadFromJsonAsync<TokenPair>();
        Assert.NotNull(pair);
        Assert.False(string.IsNullOrEmpty(pair.AccessToken));
        return pair;
    }

    [Fact(DisplayName = "IT-IAM-001: Login token opens the account; a tampered token and the token after logout are refused")]
    public async Task IT_IAM_001_SignInSessionPipeline()
    {
        await using var api = database.Api();
        using var client = api.CreateClient();
        var pair = await Login(api, client);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pair.AccessToken);
        using (var allowed = await client.GetAsync("/api/accounts/me")) Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        var parts = pair.AccessToken.Split('.');
        parts[2] = (parts[2][0] == 'a' ? "b" : "a") + parts[2][1..];
        client.DefaultRequestHeaders.Authorization = new("Bearer", string.Join('.', parts));
        using (var forged = await client.GetAsync("/api/accounts/me")) Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);

        client.DefaultRequestHeaders.Authorization = new("Bearer", pair.AccessToken);
        using (var logout = await client.PostAsync("/api/auth/logout", null)) Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using (var revoked = await client.GetAsync("/api/accounts/me")) Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact(DisplayName = "IT-IAM-002: Two concurrent refreshes of one token issue one new token and revoke the session as reuse")]
    public async Task IT_IAM_002_ConcurrentRefreshRevokesReusedSession()
    {
        await using var api = database.Api();
        using var client = api.CreateClient();
        var pair = await Login(api, client);

        var responses = await Task.WhenAll(
            client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = pair.RefreshToken }),
            client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = pair.RefreshToken }));
        try
        {
            Assert.Single(responses, x => x.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Unauthorized);
            await using var db = database.Open();
            var chain = await db.RefreshTokens.Where(x => x.SessionId == pair.SessionId).ToArrayAsync();
            Assert.Equal(2, chain.Length);
            Assert.Single(chain, x => x.ParentTokenId is not null);
            Assert.Single(chain, x => x.ReuseDetectedAt is not null);
            Assert.NotNull((await db.Sessions.SingleAsync(x => x.SessionId == pair.SessionId)).RevokedAt);
            client.DefaultRequestHeaders.Authorization = new("Bearer", pair.AccessToken);
            using var revoked = await client.GetAsync("/api/accounts/me");
            Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        }
        finally { foreach (var response in responses) response.Dispose(); }
    }

    [Fact(DisplayName = "IT-IAM-003: PostgreSQL refuses a second account whose email differs only by letter case")]
    public async Task IT_IAM_003_EmailIsUniqueIgnoringCase()
    {
        var email = "it" + Guid.NewGuid().ToString("N") + "@example.test";
        await using (var db = database.Open()) { db.Add(NewAccount(email)); await db.SaveChangesAsync(); }

        await using var duplicate = database.Open();
        duplicate.Add(NewAccount(email.ToUpperInvariant()));
        await IamDatabase.Reject(() => duplicate.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
        await using var check = database.Open();
        Assert.Equal(1, await check.Accounts.CountAsync(x => x.Email.ToLower() == email));
    }

    [Fact(DisplayName = "IT-IAM-013: Account lock revokes access and refresh; unlock requires a new login and both actions remain in history")]
    public async Task IT_IAM_013_LockUnlockSessionPipeline()
    {
        await using var api = database.Api();
        using var targetClient = api.CreateClient();
        var pair = await Login(api, targetClient);
        targetClient.DefaultRequestHeaders.Authorization = new("Bearer", pair.AccessToken);
        using (var initial = await targetClient.GetAsync("/api/accounts/me")) Assert.Equal(HttpStatusCode.OK, initial.StatusCode);
        Guid targetId;
        string targetEmail;
        await using (var db = database.Open())
        {
            targetId = (await db.Sessions.SingleAsync(x => x.SessionId == pair.SessionId)).AccountId;
            targetEmail = (await db.Accounts.SingleAsync(x => x.AccountId == targetId)).Email;
        }
        using var adminClient = api.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new("Bearer", await AdminToken(api));
        var detail = (await adminClient.GetFromJsonAsync<AdminAccountDetail>($"/api/admin/accounts/{targetId}"))!;
        using (var locked = await adminClient.PostAsJsonAsync($"/api/admin/accounts/{targetId}/suspend",
            new AdminActionRequest { Reason = "Lock integration fixture", Version = detail.Account.Version }))
            Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        using (var denied = await targetClient.GetAsync("/api/accounts/me")) Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using (var login = await targetClient.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = targetEmail, Password = Password }))
            Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        using (var refresh = await targetClient.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = pair.RefreshToken }))
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);

        detail = (await adminClient.GetFromJsonAsync<AdminAccountDetail>($"/api/admin/accounts/{targetId}"))!;
        using (var unlocked = await adminClient.PostAsJsonAsync($"/api/admin/accounts/{targetId}/reactivate",
            new AdminActionRequest { Reason = "Unlock integration fixture", Version = detail.Account.Version }))
            Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);
        using (var stillDenied = await targetClient.GetAsync("/api/accounts/me")) Assert.Equal(HttpStatusCode.Unauthorized, stillDenied.StatusCode);
        targetClient.DefaultRequestHeaders.Authorization = null;
        using var relogin = await targetClient.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = targetEmail, Password = Password });
        Assert.Equal(HttpStatusCode.OK, relogin.StatusCode);
        var freshPair = (await relogin.Content.ReadFromJsonAsync<TokenPair>())!;
        Assert.NotEqual(pair.SessionId, freshPair.SessionId);
        targetClient.DefaultRequestHeaders.Authorization = new("Bearer", freshPair.AccessToken);
        using (var allowed = await targetClient.GetAsync("/api/accounts/me")) Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        var history = (await adminClient.GetFromJsonAsync<AccountStatusHistoryEntry[]>($"/api/admin/accounts/{targetId}/status-history"))!;
        Assert.Contains(history, x => x.Action == "AccountLocked" && x.Reason == "Lock integration fixture");
        Assert.Contains(history, x => x.Action == "AccountUnlocked" && x.Reason == "Unlock integration fixture");
        using var removed = await adminClient.PostAsJsonAsync($"/api/admin/accounts/{targetId}/deactivate",
            new AdminActionRequest { Reason = "Removed operation", Version = 0 });
        Assert.Equal(HttpStatusCode.NotFound, removed.StatusCode);
    }

    // Trusted fixture setup: create an already MFA-verified SA session, signed by the real test API keys.
    private async Task<string> AdminToken(ServiceHost api)
    {
        using var scope = api.Services.CreateScope();
        var services = scope.ServiceProvider;
        await services.GetRequiredService<IAuthorizationSeeder>().SeedAsync();
        var db = services.GetRequiredService<BizConnect.IAM.Infrastructure.Persistence.IAMDbContext>();
        var admin = NewAccount(Guid.NewGuid().ToString("N") + "@admin.example.test");
        var passwords = services.GetRequiredService<IPasswordHasher>();
        var now = DateTimeOffset.UtcNow;
        db.AddRange(admin,
            new PasswordCredential { AccountId = admin.AccountId, PasswordHash = passwords.HashPassword(Password), Algorithm = passwords.Algorithm, PasswordChangedAt = now },
            new AccountSecurityState { AccountId = admin.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now });
        await db.SaveChangesAsync();
        await services.GetRequiredService<ISystemRoleAssignmentService>().GrantAsync(
            new SystemRoleGrant(admin.AccountId, "SUPER_ADMIN", ScopeType.PLATFORM, null, RoleGrantSourceType.BOOTSTRAP));
        var session = new Session { SessionId = Guid.NewGuid(), AccountId = admin.AccountId, CreatedAt = now,
            LastSeenAt = now, IdleExpiresAt = now.AddHours(1), AbsoluteExpiresAt = now.AddHours(4), MfaVerifiedAt = now };
        db.Add(session);
        db.Add(new MfaFactor { FactorId = Guid.NewGuid(), AccountId = admin.AccountId, FactorType = MfaFactorType.TOTP,
            Status = MfaFactorStatus.ACTIVE, SecretCiphertext = [1], EncryptionKeyVersion = "integration", CreatedAt = now, VerifiedAt = now });
        await db.SaveChangesAsync();
        var stamp = (await db.AccountSecurityStates.SingleAsync(x => x.AccountId == admin.AccountId)).SecurityStamp;
        return services.GetRequiredService<IAccessTokenService>().Issue(admin.AccountId, session.SessionId, stamp, now, "totp").Token;
    }
}
