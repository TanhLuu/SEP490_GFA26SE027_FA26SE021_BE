using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using OtpNet;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Administration;
public sealed partial class AdministrationWorkflowTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };
    private async Task<(HttpClient Client, TokenPair Tokens)> ApiLogin(Account account, bool mandatory = false)
    {
        var client = api.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { account.Email, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        TokenPair pair;
        if (mandatory)
        {
            var challenge = (await login.Content.ReadFromJsonAsync<MfaChallengeResult>())!;
            Assert.Equal("MFA_ENROLLMENT_REQUIRED", challenge.AuthenticationStatus);
            var setupResponse = await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/setup", new { challengeToken = challenge.MfaChallengeToken });
            Assert.Equal(HttpStatusCode.OK, setupResponse.StatusCode);
            var setup = (await setupResponse.Content.ReadFromJsonAsync<MfaSetupResult>())!;
            var code = new Totp(Base32Encoding.ToBytes(setup.ManualKey)).ComputeTotp(api.Clock.GetUtcNow().UtcDateTime);
            var complete = await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/confirm", new { challengeToken = challenge.MfaChallengeToken, setup.FactorId, code });
            Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
            pair = (await complete.Content.ReadFromJsonAsync<MfaEnrollmentResult>())!.Tokens;
        }
        else
            pair = (await login.Content.ReadFromJsonAsync<TokenPair>())!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", pair.AccessToken);
        return (client, pair);
    }

    private static async Task<string> Error(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("code").GetString()!;
    }

    [Theory]
    [InlineData("suspend", "reactivate")]
    [InlineData("deactivate", "reactivate")]
    [Trait("Suite", "API")]
    public async Task Api_admin_state_change_revokes_old_jwt_refresh_and_enforces_login_status(string action, string restore)
    {
        var super = await UserWithRole();
        var superAuth = await ApiLogin(super.Account, true);
        using var admin = superAuth.Client;
        var target = await UserWithRole("BUSINESS_OWNER");
        var login = await ApiLogin(target.Account);
        using var client = login.Client;
        var detail = (await admin.GetFromJsonAsync<AdminAccountDetail>($"/api/admin/accounts/{target.Account.AccountId}", Json))!;
        var response = await admin.PostAsJsonAsync($"/api/admin/accounts/{target.Account.AccountId}/{action}", new { version = detail.Account.Version, reason = "Tài khoản có dấu hiệu bị chiếm quyền" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var changed = (await response.Content.ReadFromJsonAsync<AdminAccountView>(Json))!;
        Assert.Equal("Tài khoản có dấu hiệu bị chiếm quyền", changed.StatusReason);
        Assert.Equal(super.Account.DisplayName, changed.StatusChangedByName);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounts/me")).StatusCode);
        using var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = login.Tokens.RefreshToken })).StatusCode);
        var deniedLogin = await anonymous.PostAsJsonAsync("/api/auth/login", new { target.Account.Email, password = Password });
        Assert.NotEqual(HttpStatusCode.OK, deniedLogin.StatusCode);
        await using (var db = fixture.CreateContext())
        {
            Assert.True(await db.AccountRoleAssignments.AnyAsync(a => a.AccountId == target.Account.AccountId));
            Assert.True(await db.PasswordCredentials.AnyAsync(c => c.AccountId == target.Account.AccountId));
            Assert.All(await db.Sessions.Where(s => s.AccountId == target.Account.AccountId).ToListAsync(), s => Assert.NotNull(s.RevokedAt));
            Assert.All(await db.RefreshTokens.Where(t => db.Sessions.Any(s => s.SessionId == t.SessionId && s.AccountId == target.Account.AccountId)).ToListAsync(), t => Assert.NotNull(t.RevokedAt));
        }

        var restored = await admin.PostAsJsonAsync($"/api/admin/accounts/{target.Account.AccountId}/{restore}", new { version = changed.Version, reason = "Đã xác minh chủ tài khoản" });
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        var stored = (await admin.GetFromJsonAsync<AdminAccountDetail>($"/api/admin/accounts/{target.Account.AccountId}", Json))!;
        Assert.Equal("Đã xác minh chủ tài khoản", stored.Account.StatusReason);
        Assert.Equal(super.Account.DisplayName, stored.Account.StatusChangedByName);
        var nextLogin = await ApiLogin(target.Account);
        nextLogin.Client.Dispose();
        // Restoring the account never resurrects credentials for the old session.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = login.Tokens.RefreshToken })).StatusCode);

        var list = await admin.GetFromJsonAsync<Page<AdminAccountView>>("/api/admin/accounts?pageSize=1", Json);
        Assert.Single(list!.Items);
    }
}
