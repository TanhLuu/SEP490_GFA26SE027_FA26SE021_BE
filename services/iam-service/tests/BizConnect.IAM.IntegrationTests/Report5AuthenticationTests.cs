using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.Report5;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests;

public sealed class Report5AuthenticationTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    private async Task<TokenPair> Login(Report5Api api, HttpClient client)
    {
        using var scope = api.Services.CreateScope();
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var now = DateTimeOffset.UtcNow;
        var account = new Account { AccountId = Guid.NewGuid(), Email = Guid.NewGuid().ToString("N") + "@example.test", DisplayName = "Integration fixture", Status = AccountStatus.ACTIVE, CreationSource = AccountCreationSource.SELF_REGISTRATION, EmailVerifiedAt = now, CreatedAt = now, UpdatedAt = now, StatusChangedAt = now };
        const string password = "Report5Fixture!9327";
        await using (var db = fixture.Open())
        {
            db.AddRange(account, new PasswordCredential { AccountId = account.AccountId, PasswordHash = passwords.HashPassword(password), Algorithm = passwords.Algorithm, PasswordChangedAt = now },
                new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now });
            await db.SaveChangesAsync();
        }
        using var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = account.Email, Password = password });
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Login: {(int)response.StatusCode}; errors: {string.Join(";", api.Errors.Select(x => x.GetType().Name + ":" + x.Message))}");
        var pair = await response.Content.ReadFromJsonAsync<TokenPair>();
        Assert.NotNull(pair); Assert.False(string.IsNullOrEmpty(pair.AccessToken));
        return pair;
    }

    [Fact(DisplayName = "IT-IAM-004: Concurrent HTTP refresh consumes one parent, issues one child and commits strict reuse revocation")]
    public async Task Concurrent_refresh_uses_real_account_lock_and_token_chain()
    {
        await using var api = fixture.Api(); using var client = api.CreateClient();
        var pair = await Login(api, client);
        var responses = await Task.WhenAll(client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = pair.RefreshToken }), client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = pair.RefreshToken }));
        try
        {
            Assert.Single(responses, x => x.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Unauthorized);
            await using var read = fixture.Open();
            var chain = await read.RefreshTokens.Where(x => x.SessionId == pair.SessionId).ToArrayAsync();
            Assert.Equal(2, chain.Length);
            Assert.Single(chain, x => x.ParentTokenId is not null);
            Assert.Single(chain, x => x.ReuseDetectedAt is not null);
            Assert.NotNull((await read.Sessions.SingleAsync(x => x.SessionId == pair.SessionId)).RevokedAt);
            client.DefaultRequestHeaders.Authorization = new("Bearer", pair.AccessToken);
            using var revoked = await client.GetAsync("/api/accounts/me"); Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        }
        finally { foreach (var response in responses) response.Dispose(); }
    }

    [Fact(DisplayName = "IT-IAM-005: Actual JWT/session pipeline accepts login token, rejects tampering and rejects it after logout")]
    public async Task Jwt_and_live_session_are_both_required()
    {
        await using var api = fixture.Api(); using var client = api.CreateClient();
        var pair = await Login(api, client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pair.AccessToken);
        using var allowed = await client.GetAsync("/api/accounts/me"); Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        var parts = pair.AccessToken.Split('.'); parts[2] = (parts[2][0] == 'a' ? "b" : "a") + parts[2][1..];
        client.DefaultRequestHeaders.Authorization = new("Bearer", string.Join('.', parts));
        using var forged = await client.GetAsync("/api/accounts/me"); Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", pair.AccessToken);
        using var logout = await client.PostAsync("/api/auth/logout", null); Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var revoked = await client.GetAsync("/api/accounts/me"); Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }
}
