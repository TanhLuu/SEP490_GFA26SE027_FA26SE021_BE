using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.IntegrationTests.Fixtures;
using BizConnect.IAM.IntegrationTests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Accounts;
[Trait("Category", "Persistence")]
public sealed class AccountWorkflowTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private const string Original = "OriginalPass42!";
    private const string Replacement = "NewExamplePass43!";
    private static string Email() => $"{Guid.NewGuid():N}@example.test";
    private static async Task<T> Use<T>(AccountApiFactory api, Func<AccountLifecycleService, Task<T>> work)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<AccountLifecycleService>());
    }

    private static async Task Use(AccountApiFactory api, Func<AccountLifecycleService, Task> work)
    {
        await using var scope = api.Services.CreateAsyncScope();
        await work(scope.ServiceProvider.GetRequiredService<AccountLifecycleService>());
    }

    private static Task<RegisteredAccount> Register(AccountApiFactory api, string? email = null) => Use(api, service => service.RegisterAsync(new() { Email = email ?? Email(), Password = Original, DisplayName = " Test User ", Phone = " 0901234567 " }));
    private static async Task<RegisteredAccount> Active(AccountApiFactory api)
    {
        var account = await Register(api);
        api.Clock.Advance(TimeSpan.FromSeconds(5));
        await Use(api, service => service.VerifyEmailAsync(api.Sender.LastToken(account.Email, AccountActionTokenPurpose.EMAIL_VERIFICATION)));
        return account;
    }

    private static async Task<string> ResetToken(AccountApiFactory api, RegisteredAccount account)
    {
        await Use(api, service => service.ForgotPasswordAsync(account.Email));
        return api.Sender.LastToken(account.Email, AccountActionTokenPurpose.PASSWORD_RESET);
    }

    private static async Task<HttpResponseMessage> Post(HttpClient client, string route, object body) => await client.PostAsJsonAsync("/api/auth/" + route, body);
    [Fact]
    [Trait("Suite", "Infrastructure")]
    public async Task Registration_security_transaction_and_case_insensitive_concurrency()
    {
        await using var api = new AccountApiFactory(fixture);
        var email = Email();
        var result = await Register(api, " " + email.ToUpperInvariant() + " ");
        await using var db = fixture.CreateContext();
        var account = await db.Accounts.SingleAsync(x => x.AccountId == result.AccountId);
        Assert.Equal(email, account.Email);
        Assert.Equal("Test User", account.DisplayName);
        Assert.Equal("0901234567", account.Phone);
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, account.Status);
        Assert.Equal(AccountCreationSource.SELF_REGISTRATION, account.CreationSource);
        Assert.Null(account.EmailVerifiedAt);
        var state = await db.AccountSecurityStates.SingleAsync(x => x.AccountId == account.AccountId);
        Assert.NotEqual(Guid.Empty, state.SecurityStamp);
        Assert.Equal(0, state.FailedLoginCount);
        Assert.Null(state.LockedUntil);
        var credential = await db.PasswordCredentials.SingleAsync(x => x.AccountId == account.AccountId);
        Assert.NotEqual(Original, credential.PasswordHash);
        Assert.Equal(1, credential.CredentialVersion);
        Assert.False(credential.MustChangePassword);
        Assert.Equal(PasswordVerification.Success, api.Services.GetRequiredService<IPasswordHasher>().Verify(credential.PasswordHash, Original));
        var token = await db.AccountActionTokens.SingleAsync(x => x.AccountId == account.AccountId);
        var raw = api.Sender.LastToken(email, AccountActionTokenPurpose.EMAIL_VERIFICATION);
        Assert.Equal(api.Services.GetRequiredService<ISecureTokenService>().Hash(raw), token.TokenHash);
        Assert.NotEqual(raw, Convert.ToBase64String(token.TokenHash));
        Assert.Equal(api.Clock.GetUtcNow().AddHours(24), token.ExpiresAt);
        Assert.False(await db.AccountRoleAssignments.AnyAsync(x => x.AccountId == account.AccountId));
        Assert.False(await db.Sessions.AnyAsync(x => x.AccountId == account.AccountId));
        Assert.False(await db.Devices.AnyAsync(x => x.AccountId == account.AccountId));
        var json = (await db.OutboxMessages.SingleAsync(x => x.AggregateId == account.AccountId)).Payload.RootElement.GetRawText();
        AssertSafe(json, Original, raw, credential.PasswordHash, Convert.ToBase64String(token.TokenHash), state.SecurityStamp.ToString());
        await AssertConcurrentEmailRegistration();
    }

    private async Task AssertConcurrentEmailRegistration()
    {
        await using var api = new AccountApiFactory(fixture);
        var email = Email();
        using var client = api.CreateClient();
        var replies = await Task.WhenAll(Post(client, "register", new { email, password = Original, displayName = "User" }), Post(client, "register", new { email = email.ToUpperInvariant(), password = Original, displayName = "User" }));
        Assert.Single(replies, x => x.StatusCode == HttpStatusCode.Created);
        var conflict = Assert.Single(replies, x => x.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal("EMAIL_ALREADY_REGISTERED", await Code(conflict));
        using var duplicate = await Post(client, "register", new { email, password = Original, displayName = "User" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        await using var db = fixture.CreateContext();
        Assert.Equal(1, await db.Accounts.CountAsync(x => x.Email == email));
        var id = await db.Accounts.Where(x => x.Email == email).Select(x => x.AccountId).SingleAsync();
        Assert.Equal(1, await db.AccountActionTokens.CountAsync(x => x.AccountId == id));
        Assert.Equal(1, await db.OutboxMessages.CountAsync(x => x.AggregateId == id));
        foreach (var response in replies)
            response.Dispose();
    }

    [Fact]
    [Trait("Suite", "Infrastructure")]
    public async Task Verification_is_atomic_single_use_and_updates_account_and_outbox()
    {
        await using var api = new AccountApiFactory(fixture);
        var account = await Register(api);
        var raw = api.Sender.LastToken(account.Email, AccountActionTokenPurpose.EMAIL_VERIFICATION);
        api.Clock.Advance(TimeSpan.FromMinutes(2));
        using var client = api.CreateClient();
        var replies = await Task.WhenAll(Post(client, "verify-email", new { token = raw }), Post(client, "verify-email", new { token = raw }));
        Assert.Single(replies, x => x.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(replies, x => x.StatusCode == HttpStatusCode.BadRequest);
        using var replay = await Post(client, "verify-email", new { token = raw });
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        await using var db = fixture.CreateContext();
        var saved = await db.Accounts.SingleAsync(x => x.AccountId == account.AccountId);
        Assert.Equal(AccountStatus.ACTIVE, saved.Status);
        Assert.Equal(api.Clock.GetUtcNow(), saved.EmailVerifiedAt);
        Assert.Equal(api.Clock.GetUtcNow(), saved.StatusChangedAt);
        Assert.Equal(api.Clock.GetUtcNow(), (await db.AccountActionTokens.SingleAsync(x => x.AccountId == account.AccountId)).ConsumedAt);
        Assert.Equal(1, await db.OutboxMessages.CountAsync(x => x.AggregateId == account.AccountId && x.EventType == "AccountEmailVerified"));
        foreach (var response in replies)
            response.Dispose();
    }

    [Fact]
    [Trait("Suite", "Infrastructure")]
    public async Task Reset_rotates_credentials_stamp_invalidates_tokens_and_revokes_sessions_atomically()
    {
        await using var api = new AccountApiFactory(fixture);
        var account = await Active(api);
        var raw = await ResetToken(api, account);
        Guid stamp;
        Guid otherTokenId;
        await using (var db = fixture.CreateContext())
        {
            stamp = (await db.AccountSecurityStates.SingleAsync(x => x.AccountId == account.AccountId)).SecurityStamp;
            var session = TestData.Session(account.AccountId);
            session.CreatedAt = api.Clock.GetUtcNow();
            session.IdleExpiresAt = session.CreatedAt.AddHours(1);
            session.AbsoluteExpiresAt = session.CreatedAt.AddDays(1);
            var refresh = TestData.RefreshToken(session.SessionId);
            refresh.ExpiresAt = api.Clock.GetUtcNow().AddDays(1);
            var other = TestData.ActionToken(account.AccountId);
            other.Purpose = AccountActionTokenPurpose.PASSWORD_RESET;
            other.ExpiresAt = api.Clock.GetUtcNow().AddHours(1);
            otherTokenId = other.TokenId;
            db.AddRange(session, refresh, other);
            await db.SaveChangesAsync();
        }

        api.Clock.Advance(TimeSpan.FromMinutes(1));
        using var client = api.CreateClient();
        var responses = await Task.WhenAll(Post(client, "reset-password", new { token = raw, newPassword = Replacement }), Post(client, "reset-password", new { token = raw, newPassword = Replacement }));
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.BadRequest);
        await using var verify = fixture.CreateContext();
        var credential = await verify.PasswordCredentials.SingleAsync(x => x.AccountId == account.AccountId);
        Assert.Equal(2, credential.CredentialVersion);
        Assert.Equal(api.Clock.GetUtcNow(), credential.PasswordChangedAt);
        var hasher = api.Services.GetRequiredService<IPasswordHasher>();
        Assert.Equal(PasswordVerification.Success, hasher.Verify(credential.PasswordHash, Replacement));
        Assert.Equal(PasswordVerification.Failed, hasher.Verify(credential.PasswordHash, Original));
        Assert.NotEqual(stamp, (await verify.AccountSecurityStates.SingleAsync(x => x.AccountId == account.AccountId)).SecurityStamp);
        var hash = api.Services.GetRequiredService<ISecureTokenService>().Hash(raw);
        Assert.NotNull((await verify.AccountActionTokens.SingleAsync(x => x.TokenHash == hash)).ConsumedAt);
        Assert.NotNull((await verify.AccountActionTokens.SingleAsync(x => x.TokenId == otherTokenId)).InvalidatedAt);
        var savedSession = await verify.Sessions.SingleAsync(x => x.AccountId == account.AccountId);
        Assert.Equal(api.Clock.GetUtcNow(), savedSession.RevokedAt);
        Assert.Equal(api.Clock.GetUtcNow(), (await verify.RefreshTokens.SingleAsync(x => x.SessionId == savedSession.SessionId)).RevokedAt);
        var json = (await verify.OutboxMessages.SingleAsync(x => x.AggregateId == account.AccountId && x.EventType == "PasswordResetCompleted")).Payload.RootElement.GetRawText();
        AssertSafe(json, raw, Replacement, credential.PasswordHash, stamp.ToString());
        Assert.All(api.Logs.Entries, entry => AssertSafe(entry, raw, Original, Replacement, credential.PasswordHash, stamp.ToString()));
        using var replay = await Post(client, "reset-password", new { token = raw, newPassword = Replacement });
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        foreach (var response in responses)
            response.Dispose();
    }

    [Fact]
    [Trait("Suite", "API")]
    public async Task Public_api_full_flow_and_openapi_never_expose_secret_response_fields()
    {
        await using var api = new AccountApiFactory(fixture);
        using var client = api.CreateClient();
        var email = Email();
        using var registered = await Post(client, "register", new { email, password = Original, displayName = "API user" });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var registrationBody = await registered.Content.ReadAsStringAsync();
        using var body = JsonDocument.Parse(registrationBody);
        Assert.Equal(new[] { "accountId", "displayName", "email", "onboardingRole", "status" }, body.RootElement.EnumerateObject().Select(x => x.Name).Order());
        Assert.Equal("BUSINESS_OWNER", body.RootElement.GetProperty("onboardingRole").GetString());
        var token = api.Sender.LastToken(email, AccountActionTokenPurpose.EMAIL_VERIFICATION);
        AssertSafe(registrationBody, token, Original, "passwordHash", "securityStamp", "tokenHash");
        using var verified = await Post(client, "verify-email", new { token });
        Assert.Equal(HttpStatusCode.NoContent, verified.StatusCode);
        using var login = await Post(client, "login", new { email, password = Original });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var forgot = await Post(client, "forgot-password", new { email });
        Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        var reset = api.Sender.LastToken(email, AccountActionTokenPurpose.PASSWORD_RESET);
        using var result = await Post(client, "reset-password", new { token = reset, newPassword = Replacement });
        Assert.Equal(HttpStatusCode.NoContent, result.StatusCode);
        using var newLogin = await Post(client, "login", new { email, password = Replacement });
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
        using var oldLogin = await Post(client, "login", new { email, password = Original });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        using var elevated = await Post(client, "register", new { email = Email(), password = Original, displayName = "User", role = "SUPER_ADMIN" });
        Assert.Equal(HttpStatusCode.BadRequest, elevated.StatusCode);
        using var invalid = await Post(client, "verify-email", new { token = "bad" });
        Assert.Equal("INVALID_ACTION_TOKEN", await Code(invalid));
        var openapi = await client.GetStringAsync("/swagger/v1/swagger.json");
        AssertSafe(openapi, "passwordHash", "securityStamp", "tokenHash", "verificationToken", "resetToken");
        using var document = JsonDocument.Parse(openapi);
        var paths = document.RootElement.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/auth/login", out _));
        Assert.Equal(2, paths.GetProperty("/api/auth/login").GetProperty("post").GetProperty("responses").GetProperty("200").GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("oneOf").GetArrayLength());
        Assert.True(paths.TryGetProperty("/api/accounts/me", out _));
        Assert.All(api.Logs.Entries, entry => AssertSafe(entry, token, reset, Original, Replacement));
    }

    private static async Task<string> Code(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.TryGetProperty("traceId", out _));
        return json.RootElement.GetProperty("code").GetString()!;
    }

    private static void AssertSafe(string text, params string[] secrets)
    {
        foreach (var secret in secrets)
            Assert.DoesNotContain(secret, text, StringComparison.Ordinal);
    }
}
