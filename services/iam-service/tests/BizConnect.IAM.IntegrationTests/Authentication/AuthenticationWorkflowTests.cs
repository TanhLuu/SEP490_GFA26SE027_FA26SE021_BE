using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Security;
using BizConnect.IAM.IntegrationTests.Accounts;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Authentication;
[Trait("Category", "Persistence")]
public sealed class AuthenticationWorkflowTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private const string Password = "ExamplePass42!";
    private const string NewPassword = "ReplacementPass43!";
    // Same enum-as-string contract as the API (Program.cs JsonStringEnumConverter).
    private static readonly JsonSerializerOptions ApiJson = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
    private static async Task<RegisteredAccount> Account(AccountApiFactory api, bool active = true)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<AccountLifecycleService>();
        var account = await service.RegisterAsync(new() { Email = $"{Guid.NewGuid():N}@example.test", Password = Password, DisplayName = "Auth User" });
        if (active)
            await service.VerifyEmailAsync(api.Sender.LastToken(account.Email, AccountActionTokenPurpose.EMAIL_VERIFICATION));
        return account;
    }

    private static async Task<TokenPair> Login(AccountApiFactory api, RegisteredAccount account, string? device = null, string password = Password)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return Assert.IsType<TokenPair>(await scope.ServiceProvider.GetRequiredService<AuthenticationService>().LoginAsync(new() { Email = " " + account.Email.ToUpperInvariant() + " ", Password = password, Device = device is null ? null : new LoginDevice { Identifier = device, Name = "Browser", Platform = "Windows", Browser = "Chrome" } }, IPAddress.Loopback));
    }

    private static async Task<TokenPair> Refresh(AccountApiFactory api, string token)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AuthenticationService>().RefreshAsync(token);
    }

    private static HttpClient Client(AccountApiFactory api, TokenPair? pair = null)
    {
        var client = api.CreateClient();
        if (pair is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pair.AccessToken);
        return client;
    }

    private static async Task<string> Code(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("code").GetString()!;
    }

    [Fact]
    [Trait("Suite", "Infrastructure")]
    public async Task Login_secret_storage_account_state_and_live_session_validation()
    {
        await using var api = new AccountApiFactory(fixture);
        var account = await Account(api);
        var device = Guid.NewGuid().ToString();
        var pair = await Login(api, account, device);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(pair.AccessToken);
        Assert.Equal("RS256", jwt.Header.Alg);
        Assert.Equal("test-key", jwt.Header.Kid);
        Assert.Equal(account.AccountId.ToString(), jwt.Subject);
        Assert.Equal(pair.SessionId.ToString(), jwt.Claims.Single(x => x.Type == "sid").Value);
        Assert.Equal("pwd", jwt.Claims.Single(x => x.Type == "amr").Value);
        Assert.Equal("https://iam.test", jwt.Issuer);
        Assert.Equal("bizconnect.test", Assert.Single(jwt.Audiences));
        Assert.Equal(api.Clock.GetUtcNow().AddMinutes(15).UtcDateTime, jwt.ValidTo);
        Assert.Equal(api.Clock.GetUtcNow().UtcDateTime, jwt.ValidFrom);
        Assert.Contains(jwt.Claims, x => x.Type == "iat");
        Assert.DoesNotContain(jwt.Claims, x => x.Type is "role" or "permission" or "email");
        await using var db = fixture.CreateContext();
        var session = await db.Sessions.SingleAsync(x => x.SessionId == pair.SessionId);
        Assert.Null(session.MfaVerifiedAt);
        Assert.Equal(IPAddress.Loopback, session.IpAddress);
        Assert.Equal(api.Clock.GetUtcNow().AddMinutes(30), session.IdleExpiresAt);
        Assert.Equal(api.Clock.GetUtcNow().AddDays(7), session.AbsoluteExpiresAt);
        var storedDevice = await db.Devices.SingleAsync(x => x.DeviceId == session.DeviceId);
        var hash = api.Services.GetRequiredService<ISecureTokenService>();
        Assert.Equal(hash.Hash(device), storedDevice.DeviceIdentifierHash);
        var token = await db.RefreshTokens.SingleAsync(x => x.SessionId == session.SessionId);
        Assert.Equal(hash.Hash(pair.RefreshToken), token.TokenHash);
        Assert.Equal(32, token.TokenHash.Length);
        Assert.Equal(43, pair.RefreshToken.Length);
        Assert.Null(token.ParentTokenId);
        Assert.Equal(session.AbsoluteExpiresAt, token.ExpiresAt);
        // Read all persisted columns as PostgreSQL JSON, including inet fields.
        var persistedAuthentication = await db.Database.SqlQuery<string>($"""
            SELECT jsonb_build_object('session', to_jsonb(s), 'device', to_jsonb(d), 'refreshToken', to_jsonb(r))::text AS "Value"
            FROM session s JOIN device d ON d.device_id = s.device_id
            JOIN refresh_token r ON r.session_id = s.session_id
            WHERE s.session_id = {session.SessionId}
            """).SingleAsync();
        Assert.DoesNotContain(pair.AccessToken, persistedAuthentication);
        Assert.DoesNotContain(pair.RefreshToken, persistedAuthentication);
        var state = await db.AccountSecurityStates.SingleAsync(x => x.AccountId == account.AccountId);
        Assert.Equal(state.SecurityStamp.ToString(), jwt.Claims.Single(x => x.Type == "sst").Value);
        Assert.Equal(0, state.FailedLoginCount);
        Assert.Equal(api.Clock.GetUtcNow(), state.LastSuccessfulLoginAt);
        var events = await db.OutboxMessages.Where(x => x.AggregateId == account.AccountId).ToListAsync();
        Assert.Contains(events, x => x.EventType == "AccountLoggedIn");
        foreach (var secret in new[]
        {
            Password,
            pair.AccessToken,
            pair.RefreshToken,
            device,
            state.SecurityStamp.ToString()
        }

        )
        {
            Assert.All(events, x => Assert.DoesNotContain(secret, x.Payload.RootElement.GetRawText()));
            Assert.All(api.Logs.Entries, x => Assert.DoesNotContain(secret, x));
        }

        using var client = Client(api, pair);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/accounts/me")).StatusCode);
        Assert.DoesNotContain(pair.AccessToken, pair.ToString()!);
        var lockedAccount = await Account(api);
        for (var i = 0; i < 5; i++)
            Assert.Equal("INVALID_CREDENTIALS", (await Assert.ThrowsAsync<IamException>(() => Login(api, lockedAccount, password: "WrongPassword42!"))).Code);
        Assert.Equal("ACCOUNT_TEMPORARILY_LOCKED", (await Assert.ThrowsAsync<IamException>(() => Login(api, lockedAccount))).Code);
        var failures = await db.AccountSecurityStates.AsNoTracking().SingleAsync(x => x.AccountId == lockedAccount.AccountId);
        Assert.Equal(5, failures.FailedLoginCount);
        Assert.NotNull(failures.LockedUntil);
        Assert.False(await db.Sessions.AnyAsync(x => x.AccountId == lockedAccount.AccountId));
        api.Clock.Advance(TimeSpan.FromMinutes(15));
        await Login(api, lockedAccount);
        Assert.Equal(0, (await db.AccountSecurityStates.AsNoTracking().SingleAsync(x => x.AccountId == lockedAccount.AccountId)).FailedLoginCount);
        await AssertNonActiveAccountsCannotLogin();
        await AssertRevokedSessionAndRotatedStampInvalidateJwt();
    }

    private async Task AssertNonActiveAccountsCannotLogin()
    {
        await Scenario(AccountStatus.PENDING_VERIFICATION, "EMAIL_VERIFICATION_REQUIRED");
        await Scenario(AccountStatus.LOCKED, "ACCOUNT_SUSPENDED");
        await Scenario(AccountStatus.SUSPENDED, "ACCOUNT_SUSPENDED");
        await Scenario(AccountStatus.DEACTIVATED, "ACCOUNT_DEACTIVATED");
        async Task Scenario(AccountStatus status, string code)
        {
            await using var api = new AccountApiFactory(fixture);
            var account = await Account(api);
            await using var db = fixture.CreateContext();
            await db.Accounts.Where(x => x.AccountId == account.AccountId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, status));
            Assert.Equal(code, (await Assert.ThrowsAsync<IamException>(() => Login(api, account))).Code);
            Assert.Equal("INVALID_CREDENTIALS", (await Assert.ThrowsAsync<IamException>(() => Login(api, account, password: "wrong"))).Code);
            Assert.False(await db.Sessions.AnyAsync(x => x.AccountId == account.AccountId));
        }
    }

    [Fact]
    [Trait("Suite", "Infrastructure")]
    public async Task Concurrent_refresh_exactly_one_consumes_then_strict_reuse_revokes_winner()
    {
        await using var api = new AccountApiFactory(fixture);
        var account = await Account(api);
        var initial = await Login(api, account);
        var first = await Refresh(api, initial.RefreshToken);
        Assert.Equal(initial.SessionId, first.SessionId);
        Assert.NotEqual(initial.RefreshToken, first.RefreshToken);
        await using (var rotated = fixture.CreateContext())
        {
            var hashes = api.Services.GetRequiredService<ISecureTokenService>();
            var parent = await rotated.RefreshTokens.SingleAsync(x => x.TokenHash == hashes.Hash(initial.RefreshToken));
            var successor = await rotated.RefreshTokens.SingleAsync(x => x.TokenHash == hashes.Hash(first.RefreshToken));
            Assert.NotNull(parent.ConsumedAt);
            Assert.Equal(parent.RefreshTokenId, successor.ParentTokenId);
            Assert.Null(successor.ConsumedAt);
        }
        async Task<TokenPair?> Attempt()
        {
            try
            {
                return await Refresh(api, first.RefreshToken);
            }
            catch (IamException ex)
            {
                Assert.Equal("INVALID_REFRESH_TOKEN", ex.Code);
                return null;
            }
        }

        var outcomes = await Task.WhenAll(Attempt(), Attempt());
        var winner = Assert.Single(outcomes, x => x is not null)!;
        Assert.Single(outcomes, x => x is null);
        await Assert.ThrowsAsync<IamException>(() => Refresh(api, winner.RefreshToken));
        await using var db = fixture.CreateContext();
        var rows = await db.RefreshTokens.Where(x => x.SessionId == first.SessionId).ToListAsync();
        Assert.Equal(3, rows.Count);
        Assert.Equal(2, rows.Count(x => x.ConsumedAt is not null));
        Assert.Single(rows, x => x.ReuseDetectedAt is not null);
        Assert.All(rows, x => Assert.NotNull(x.RevokedAt));
        Assert.NotNull((await db.Sessions.SingleAsync(x => x.SessionId == first.SessionId)).RevokedAt);
    }

    private async Task AssertRevokedSessionAndRotatedStampInvalidateJwt()
    {
        await Scenario("session");
        await Scenario("stamp");
        async Task Scenario(string mutation)
        {
            await using var api = new AccountApiFactory(fixture);
            var account = await Account(api);
            var pair = await Login(api, account, "logical-device");
            await Mutate(api, account, pair, mutation);
            using var client = Client(api, pair);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounts/me")).StatusCode);
        }
    }

    private async Task Mutate(AccountApiFactory api, RegisteredAccount account, TokenPair pair, string mutation)
    {
        await using var db = fixture.CreateContext();
        var now = api.Clock.GetUtcNow();
        switch (mutation)
        {
            case "stamp":
                await db.AccountSecurityStates.Where(x => x.AccountId == account.AccountId).ExecuteUpdateAsync(s => s.SetProperty(x => x.SecurityStamp, Guid.NewGuid()));
                break;
            case "suspended":
            case "deactivated":
            case "locked":
                var status = Enum.Parse<AccountStatus>(mutation.ToUpperInvariant());
                await db.Accounts.Where(x => x.AccountId == account.AccountId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, status));
                break;
            case "unverified":
                await db.Accounts.Where(x => x.AccountId == account.AccountId).ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailVerifiedAt, (DateTimeOffset? )null));
                break;
            case "session":
                await db.Sessions.Where(x => x.SessionId == pair.SessionId).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now));
                break;
            case "idle":
                await db.Sessions.Where(x => x.SessionId == pair.SessionId).ExecuteUpdateAsync(s => s.SetProperty(x => x.IdleExpiresAt, now));
                break;
            case "absolute":
                await db.Sessions.Where(x => x.SessionId == pair.SessionId).ExecuteUpdateAsync(s => s.SetProperty(x => x.IdleExpiresAt, now).SetProperty(x => x.AbsoluteExpiresAt, now));
                break;
            case "device":
                await db.Devices.Where(x => x.AccountId == account.AccountId).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now));
                break;
            case "refresh-expired":
                await db.RefreshTokens.Where(x => x.SessionId == pair.SessionId).ExecuteUpdateAsync(s => s.SetProperty(x => x.IssuedAt, now.AddMinutes(-1)).SetProperty(x => x.ExpiresAt, now));
                break;
            case "refresh-revoked":
                await db.RefreshTokens.Where(x => x.SessionId == pair.SessionId).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now));
                break;
        }
    }

    [Fact]
    [Trait("Suite", "API")]
    public async Task Profile_change_password_and_logout_http_flow()
    {
        await using var api = new AccountApiFactory(fixture);
        var account = await Account(api);
        using var client = Client(api);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = account.Email, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var pair = (await login.Content.ReadFromJsonAsync<TokenPair>())!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", pair.AccessToken);
        var profile = await client.GetFromJsonAsync<AccountProfile>("/api/accounts/me", ApiJson);
        Assert.Equal(account.AccountId, profile!.AccountId);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync("/api/accounts/me", new { accountId = Guid.NewGuid(), displayName = "Injected" })).StatusCode);
        var patch = await client.PatchAsJsonAsync("/api/accounts/me", new { displayName = "Updated", phone = "0901234567" });
        Assert.Equal("Updated", (await patch.Content.ReadFromJsonAsync<AccountProfile>(ApiJson))!.DisplayName);
        var boundary = await client.PatchAsJsonAsync("/api/accounts/me", new { displayName = new string('n', 150), phone = "0912345678" });  // Phones are 10-digit Vietnamese numbers.
        Assert.Equal(HttpStatusCode.OK, boundary.StatusCode);
        var boundedProfile = (await boundary.Content.ReadFromJsonAsync<AccountProfile>(ApiJson))!;
        Assert.Equal(150, boundedProfile.DisplayName.Length);
        Assert.Equal("0912345678", boundedProfile.Phone);
        foreach (var invalid in new[] { new { displayName = new string('n', 151), phone = "0901234567" }, new { displayName = "Name", phone = "123" }, new { displayName = "Name", phone = "1901234567" }, new { displayName = " ", phone = "0901234567" } })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync("/api/accounts/me", invalid)).StatusCode);
        Assert.Equal(boundedProfile, await client.GetFromJsonAsync<AccountProfile>("/api/accounts/me", ApiJson));
        var normalized = await client.PatchAsJsonAsync("/api/accounts/me", new { displayName = " Updated ", phone = " " });
        Assert.Equal(HttpStatusCode.OK, normalized.StatusCode);
        var normalizedProfile = (await normalized.Content.ReadFromJsonAsync<AccountProfile>(ApiJson))!;
        Assert.Equal("Updated", normalizedProfile.DisplayName);
        Assert.Null(normalizedProfile.Phone);
        var changed = await client.PostAsJsonAsync("/api/accounts/me/change-password", new { currentPassword = Password, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal("", await changed.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounts/me")).StatusCode);
        await Assert.ThrowsAsync<IamException>(() => Refresh(api, pair.RefreshToken));
        await Assert.ThrowsAsync<IamException>(() => Login(api, account));
        var replacement = await Login(api, account, password: NewPassword);
        client.DefaultRequestHeaders.Authorization = new("Bearer", replacement.AccessToken);
        var refreshed = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = replacement.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        await using var scope = api.Services.CreateAsyncScope();
        // Idempotent application command; revoked HTTP credentials are intentionally no longer valid.
        await scope.ServiceProvider.GetRequiredService<AuthenticationService>().LogoutAsync(account.AccountId, replacement.SessionId);
        var successor = (await refreshed.Content.ReadFromJsonAsync<TokenPair>())!;
        await Assert.ThrowsAsync<IamException>(() => Refresh(api, successor.RefreshToken));
    }

    [Fact]
    [Trait("Suite", "API")]
    public async Task Session_device_lists_ownership_device_scope_and_logout_all()
    {
        await using var api = new AccountApiFactory(fixture);
        var account = await Account(api);
        var other = await Account(api);
        var first = await Login(api, account, "first");
        var sibling = await Login(api, account, "first");
        var second = await Login(api, account, "second");
        var foreign = await Login(api, other, "foreign");
        using var client = Client(api, second);
        using var foreignClient = Client(api, foreign);
        var sessions = (await client.GetFromJsonAsync<List<SessionView>>("/api/accounts/me/sessions"))!;
        Assert.Equal(3, sessions.Count);
        var pageOne = (await client.GetFromJsonAsync<List<SessionView>>("/api/accounts/me/sessions?pageSize=1"))!;
        var pageTwo = (await client.GetFromJsonAsync<List<SessionView>>("/api/accounts/me/sessions?page=2&pageSize=1"))!;
        Assert.NotEqual(Assert.Single(pageOne).SessionId, Assert.Single(pageTwo).SessionId);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/accounts/me/sessions?pageSize=101")).StatusCode);
        Assert.Single(sessions, x => x.IsCurrent);
        Assert.DoesNotContain(sessions, x => x.SessionId == foreign.SessionId);
        var devices = (await client.GetFromJsonAsync<List<DeviceView>>("/api/accounts/me/devices"))!;
        Assert.Equal(2, devices.Count);
        Assert.Single((await client.GetFromJsonAsync<List<DeviceView>>("/api/accounts/me/devices?pageSize=1"))!);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/accounts/me/devices?page=0")).StatusCode);
        var foreignDevice = Assert.Single((await foreignClient.GetFromJsonAsync<List<DeviceView>>("/api/accounts/me/devices"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/accounts/me/sessions/{foreign.SessionId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/accounts/me/devices/{foreignDevice.DeviceId}")).StatusCode);
        var firstDevice = sessions.Single(x => x.SessionId == first.SessionId).DeviceId;
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/accounts/me/devices/{firstDevice}")).StatusCode);
        using var firstClient = Client(api, first);
        using var siblingClient = Client(api, sibling);
        Assert.Equal(HttpStatusCode.Unauthorized, (await firstClient.GetAsync("/api/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await siblingClient.GetAsync("/api/accounts/me")).StatusCode);
        await Assert.ThrowsAsync<IamException>(() => Refresh(api, first.RefreshToken));
        Assert.Equal("DEVICE_REVOKED", (await Assert.ThrowsAsync<IamException>(() => Login(api, account, "first"))).Code);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/accounts/me")).StatusCode);
        var another = await Login(api, account);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout-all", null)).StatusCode);
        using var anotherClient = Client(api, another);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anotherClient.GetAsync("/api/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await foreignClient.GetAsync("/api/accounts/me")).StatusCode);
        await using var db = fixture.CreateContext();
        Assert.All(await db.Sessions.Where(x => x.AccountId == account.AccountId).ToListAsync(), x => Assert.NotNull(x.RevokedAt));
        Assert.All(await db.RefreshTokens.Where(x => db.Sessions.Any(s => s.SessionId == x.SessionId && s.AccountId == account.AccountId)).ToListAsync(), x => Assert.NotNull(x.RevokedAt));
    }
}
