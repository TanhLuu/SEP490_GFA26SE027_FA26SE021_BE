using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Security;
using BizConnect.IAM.IntegrationTests.Accounts;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OtpNet;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Mfa;
[Trait("Category", "Persistence")]
public sealed class MfaWorkflowTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private const string Password = "MfaExamplePass42!";
    private static HttpClient Client(AccountApiFactory api, string? token = null)
    {
        var client = api.CreateClient();
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return client;
    }

    private static async Task<RegisteredAccount> Account(AccountApiFactory api)
    {
        using var client = Client(api);
        var email = $"{Guid.NewGuid():N}@example.test";
        var response = await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password, displayName = "MFA User" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var account = (await response.Content.ReadFromJsonAsync<RegisteredAccount>())!;
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/verify-email", new { token = api.Sender.LastToken(email, AccountActionTokenPurpose.EMAIL_VERIFICATION) })).StatusCode);
        return account;
    }

    private static async Task<LoginResult> Login(AccountApiFactory api, RegisteredAccount account)
    {
        using var client = Client(api);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = account.Email, password = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        if (json.Contains("mfaChallengeToken"))
        {
            Assert.DoesNotContain("accessToken", json);
            Assert.DoesNotContain("refreshToken", json);
            return JsonSerializer.Deserialize<MfaChallengeResult>(json, options)!;
        }

        return JsonSerializer.Deserialize<TokenPair>(json, options)!;
    }

    private static string Code(AccountApiFactory api, MfaSetupResult setup) => new Totp(Base32Encoding.ToBytes(setup.ManualKey)).ComputeTotp(api.Clock.GetUtcNow().UtcDateTime);
    private static async Task<string> ErrorCode(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("code").GetString()!;
    }

    private static async Task<MfaSetupResult> Setup(HttpClient client, bool reset = false)
    {
        var response = await client.PostAsJsonAsync("/api/accounts/me/mfa/totp/" + (reset ? "reset" : "setup"), new { currentPassword = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        return (await response.Content.ReadFromJsonAsync<MfaSetupResult>())!;
    }

    private static async Task<MfaRecoveryResult> Confirm(AccountApiFactory api, HttpClient client, MfaSetupResult setup, bool reset = false)
    {
        var response = await client.PostAsJsonAsync("/api/accounts/me/mfa/totp/" + (reset ? "reset/confirm" : "confirm"), new { factorId = setup.FactorId, code = Code(api, setup) });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MfaRecoveryResult>())!;
    }

    private static async Task<(RegisteredAccount Account, TokenPair Old, MfaSetupResult Setup, MfaRecoveryResult Codes)> Enable(AccountApiFactory api)
    {
        var account = await Account(api);
        var pair = Assert.IsType<TokenPair>(await Login(api, account));
        using var client = Client(api, pair.AccessToken);
        var setup = await Setup(client);
        var codes = await Confirm(api, client, setup);
        api.Clock.Advance(TimeSpan.FromSeconds(30));
        return (account, pair, setup, codes);
    }

    private static async Task<HttpResponseMessage> Verify(AccountApiFactory api, MfaChallengeResult challenge, string code, bool recovery = false)
    {
        using var client = Client(api);
        return recovery ? await client.PostAsJsonAsync("/api/auth/mfa/recovery", new { challengeToken = challenge.MfaChallengeToken, recoveryCode = code }) : await client.PostAsJsonAsync("/api/auth/mfa/verify", new { challengeToken = challenge.MfaChallengeToken, code });
    }

    private static async Task<TokenPair> Authenticate(AccountApiFactory api, RegisteredAccount account, MfaSetupResult setup, string? recoveryCode = null)
    {
        var challenge = Assert.IsType<MfaChallengeResult>(await Login(api, account));
        var response = await Verify(api, challenge, recoveryCode ?? Code(api, setup), recoveryCode is not null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TokenPair>())!;
    }

    [Fact]
    [Trait("Suite", "API")]
    public async Task Optional_mfa_enrollment_secret_storage_and_atomic_code_consumption()
    {
        await using var api = new AccountApiFactory(fixture);
        var account = await Account(api);
        var passwordOnly = Assert.IsType<TokenPair>(await Login(api, account));
        Assert.Equal("false", new JwtSecurityTokenHandler().ReadJwtToken(passwordOnly.AccessToken).Claims.Single(x => x.Type == "mfa").Value);
        using var client = Client(api, passwordOnly.AccessToken);
        var setup = await Setup(client);
        await using var db = fixture.CreateContext();
        var pending = await db.MfaFactors.AsNoTracking().SingleAsync(x => x.AccountId == account.AccountId);
        Assert.Equal(MfaFactorStatus.PENDING, pending.Status);
        Assert.Equal("test-v1", pending.EncryptionKeyVersion);
        Assert.False(pending.SecretCiphertext.SequenceEqual(Base32Encoding.ToBytes(setup.ManualKey)));
        var stamp = (await db.AccountSecurityStates.AsNoTracking().SingleAsync(x => x.AccountId == account.AccountId)).SecurityStamp;
        var codes = await Confirm(api, client, setup);
        Assert.True(codes.RequiresReauthentication);
        Assert.Equal(10, codes.RecoveryCodes.Count);
        var factor = await db.MfaFactors.AsNoTracking().SingleAsync(x => x.FactorId == setup.FactorId);
        Assert.Equal(MfaFactorStatus.ACTIVE, factor.Status);
        Assert.NotNull(factor.VerifiedAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(api.Clock.GetUtcNow().ToUnixTimeSeconds() / 30 * 30), factor.LastUsedAt);
        Assert.NotEqual(stamp, (await db.AccountSecurityStates.AsNoTracking().SingleAsync(x => x.AccountId == account.AccountId)).SecurityStamp);
        Assert.NotNull((await db.Sessions.AsNoTracking().SingleAsync(x => x.SessionId == passwordOnly.SessionId)).RevokedAt);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounts/me")).StatusCode);
        var rows = await db.MfaRecoveryCodes.Where(x => x.FactorId == setup.FactorId).ToListAsync();
        Assert.Equal(10, rows.Count);
        var hash = api.Services.GetRequiredService<IRecoveryCodeService>();
        Assert.All(codes.RecoveryCodes, code => Assert.Contains(rows, r => r.CodeHash.SequenceEqual(hash.Hash(code)!)));
        Assert.All(codes.RecoveryCodes, code => Assert.DoesNotContain(code, JsonSerializer.Serialize(rows)));
        var challenge = Assert.IsType<MfaChallengeResult>(await Login(api, account));
        Assert.Equal("MFA_REQUIRED", challenge.AuthenticationStatus);
        var sid = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(challenge.MfaChallengeToken).Claims.Single(x => x.Type == "sid").Value);
        var session = await db.Sessions.AsNoTracking().SingleAsync(x => x.SessionId == sid);
        Assert.Null(session.MfaVerifiedAt);
        Assert.Equal(challenge.ChallengeExpiresAt, session.AbsoluteExpiresAt);
        Assert.Equal(session.AbsoluteExpiresAt, session.IdleExpiresAt);
        Assert.False(await db.RefreshTokens.AnyAsync(x => x.SessionId == sid));
        using var restricted = Client(api, challenge.MfaChallengeToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await restricted.GetAsync("/api/accounts/me")).StatusCode);
        Assert.Equal("MFA_CODE_REPLAYED", await ErrorCode(await Verify(api, challenge, Code(api, setup))));
        api.Clock.Advance(TimeSpan.FromSeconds(30));
        var verified = await Verify(api, challenge, Code(api, setup));
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        var full = (await verified.Content.ReadFromJsonAsync<TokenPair>())!;
        Assert.Equal(sid, full.SessionId);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(full.AccessToken);
        Assert.Equal("true", jwt.Claims.Single(x => x.Type == "mfa").Value);
        Assert.Equal(new[] { "otp", "pwd" }, jwt.Claims.Where(x => x.Type == "amr").Select(x => x.Value).Order());
        using var authenticated = Client(api, full.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await authenticated.GetAsync("/api/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await authenticated.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await authenticated.GetAsync("/api/accounts/me")).StatusCode);
        var events = await db.OutboxMessages.Where(x => x.AggregateId == account.AccountId).ToListAsync();
        foreach (var secret in codes.RecoveryCodes.Concat(new[] { Password, setup.ManualKey, setup.OtpauthUri, challenge.MfaChallengeToken, full.AccessToken, full.RefreshToken }))
        {
            Assert.All(events, x => Assert.DoesNotContain(secret, x.Payload.RootElement.GetRawText()));
            Assert.All(api.Logs.Entries, x => Assert.DoesNotContain(secret, x));
        }

        await AssertConcurrentOtpAndRecoveryConsumption();
    }

    private async Task AssertConcurrentOtpAndRecoveryConsumption()
    {
        await Scenario(false, true);
        await Scenario(true, false);
        async Task Scenario(bool recovery, bool sameChallenge)
        {
            await using var api = new AccountApiFactory(fixture);
            var enabled = await Enable(api);
            var first = Assert.IsType<MfaChallengeResult>(await Login(api, enabled.Account));
            var second = sameChallenge ? first : Assert.IsType<MfaChallengeResult>(await Login(api, enabled.Account));
            var code = recovery ? enabled.Codes.RecoveryCodes[0] : Code(api, enabled.Setup);
            var results = await Task.WhenAll(Verify(api, first, code, recovery), Verify(api, second, code, recovery));
            var winner = Assert.Single(results, x => x.StatusCode == HttpStatusCode.OK);
            Assert.Single(results, x => x.StatusCode == HttpStatusCode.Unauthorized);
            var pair = (await winner.Content.ReadFromJsonAsync<TokenPair>())!;
            await using var db = fixture.CreateContext();
            Assert.Equal(1, await db.Sessions.CountAsync(x => x.AccountId == enabled.Account.AccountId && x.MfaVerifiedAt != null));
            Assert.Equal(1, await db.RefreshTokens.CountAsync(x => x.SessionId == pair.SessionId));
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(pair.AccessToken);
            Assert.Contains(jwt.Claims, x => x.Type == "amr" && x.Value == (recovery ? "recovery" : "otp"));
            Assert.Equal(HttpStatusCode.Unauthorized, (await Verify(api, first, code, recovery)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Verify(api, second, code, recovery)).StatusCode);
            if (recovery)
                Assert.Equal(1, await db.MfaRecoveryCodes.CountAsync(x => x.FactorId == enabled.Setup.FactorId && x.UsedAt != null));
        }
    }

    private async Task AddRole(AccountApiFactory api, RegisteredAccount account, string code, string variation = "active")
    {
        await using var db = fixture.CreateContext();
        var now = api.Clock.GetUtcNow();
        var role = variation == "custom" ? null : await db.Roles.SingleOrDefaultAsync(x => x.Code == code && x.RoleType == RoleType.SYSTEM);
        if (role is null)
        {
            role = new Role
            {
                RoleId = Guid.NewGuid(),
                Code = code,
                Name = code,
                RoleType = variation == "custom" ? RoleType.CUSTOM : RoleType.SYSTEM,
                OwnerScopeType = variation == "custom" ? OwnerScopeType.TENANT : OwnerScopeType.PLATFORM,
                OwnerScopeId = variation == "custom" ? Guid.NewGuid() : null,
                Status = RoleStatus.ACTIVE,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Roles.Add(role);
        }

        if (variation == "inactive-role")
            role.Status = RoleStatus.INACTIVE;
        db.AccountRoleAssignments.Add(new AccountRoleAssignment { AssignmentId = Guid.NewGuid(), AccountId = account.AccountId, RoleId = role.RoleId, TargetScopeType = ScopeType.PLATFORM, Status = variation == "revoked" ? RoleAssignmentStatus.REVOKED : RoleAssignmentStatus.ACTIVE, GrantSourceType = RoleGrantSourceType.MANUAL, EffectiveFrom = variation == "future" ? now.AddHours(1) : now.AddHours(-1), ExpiresAt = variation == "expired" ? now.AddMinutes(-1) : null, CreatedAt = now });
        await db.SaveChangesAsync();
    // Each account is distinct; tests reset shared role status after evaluating it.
    }

    [Fact]
    [Trait("Suite", "API")]
    public async Task Mandatory_enrollment_promotes_same_session_with_new_stamp_and_cannot_disable()
    {
        await Scenario("SUPER_ADMIN");
        await Scenario("ASSOCIATION_ADMIN");
        async Task Scenario(string role)
        {
            await using var api = new AccountApiFactory(fixture);
            var account = await Account(api);
            var old = Assert.IsType<TokenPair>(await Login(api, account));
            await AddRole(api, account, role);
            var challenge = Assert.IsType<MfaChallengeResult>(await Login(api, account));
            using var client = Client(api, challenge.MfaChallengeToken);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounts/me")).StatusCode);
            var setupResponse = await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/setup", new { challengeToken = challenge.MfaChallengeToken });
            Assert.Equal(HttpStatusCode.OK, setupResponse.StatusCode);
            var setup = (await setupResponse.Content.ReadFromJsonAsync<MfaSetupResult>())!;
            var response = await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/confirm", new { challengeToken = challenge.MfaChallengeToken, factorId = setup.FactorId, code = Code(api, setup) });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var completed = (await response.Content.ReadFromJsonAsync<MfaEnrollmentResult>())!;
            var original = new JwtSecurityTokenHandler().ReadJwtToken(challenge.MfaChallengeToken);
            Assert.Equal(original.Claims.Single(x => x.Type == "sid").Value, completed.Tokens.SessionId.ToString());
            Assert.Equal(10, completed.RecoveryCodes.Count);
            await using var db = fixture.CreateContext();
            var session = await db.Sessions.SingleAsync(x => x.SessionId == completed.Tokens.SessionId);
            Assert.NotNull(session.MfaVerifiedAt);
            Assert.Null(session.RevokedAt);
            Assert.Equal(api.Clock.GetUtcNow().AddDays(7), session.AbsoluteExpiresAt);
            Assert.NotNull((await db.Sessions.SingleAsync(x => x.SessionId == old.SessionId)).RevokedAt);
            var stamp = (await db.AccountSecurityStates.SingleAsync(x => x.AccountId == account.AccountId)).SecurityStamp;
            Assert.NotEqual(original.Claims.Single(x => x.Type == "sst").Value, stamp.ToString());
            Assert.Equal(stamp.ToString(), new JwtSecurityTokenHandler().ReadJwtToken(completed.Tokens.AccessToken).Claims.Single(x => x.Type == "sst").Value);
            client.DefaultRequestHeaders.Authorization = new("Bearer", completed.Tokens.AccessToken);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/accounts/me")).StatusCode);
            using var disable = new HttpRequestMessage(HttpMethod.Delete, "/api/accounts/me/mfa/totp")
            {
                Content = JsonContent.Create(new { currentPassword = Password })
            };
            Assert.Equal("MFA_REQUIRED_BY_POLICY", await ErrorCode(await client.SendAsync(disable)));
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/confirm", new { challengeToken = challenge.MfaChallengeToken, factorId = setup.FactorId, code = Code(api, setup) })).StatusCode);
        }
    }
}
