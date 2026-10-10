using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Invitations;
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

    private async Task<InvitationView> ApiInvite(HttpClient client, RoleView role, Scope scope, string email)
    {
        var response = await client.PostAsJsonAsync("/api/access-invitations", new { inviteeEmail = email, role.RoleId, targetScopeType = scope.Type.ToString(), targetScopeId = scope.Id });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        return (await response.Content.ReadFromJsonAsync<InvitationView>(Json))!;
    }

    [Fact]
    [Trait("Suite", "API")]
    public async Task Staff_invitation_http_onboarding_existing_accept_and_authority_revalidation()
    {
        await Scenario("ASSOCIATION_ADMIN", false);
        await Scenario("ASSOCIATION_ADMIN", true);
        await AssertResendInvalidatesTokenAndRevalidatesInviter();
        async Task Scenario(string code, bool existing)
        {
            var owner = await UserWithRole(code);
            var auth = await ApiLogin(owner.Account, code == "ASSOCIATION_ADMIN");
            using var client = auth.Client;
            var createRole = await client.PostAsJsonAsync("/api/roles", new { code = "STAFF", name = "Staff", ownerScopeType = owner.Scope.Type.ToString(), ownerScopeId = owner.Scope.Id });
            Assert.Equal(HttpStatusCode.Created, createRole.StatusCode);
            var role = (await createRole.Content.ReadFromJsonAsync<RoleView>(Json))!;
            var set = await client.PutAsJsonAsync($"/api/roles/{role.RoleId}/permissions", new { role.Version, permissionCodes = new[] { "iam.roles.read" } });
            Assert.Equal(HttpStatusCode.OK, set.StatusCode);
            var email = $"{Guid.NewGuid():N}@example.test";
            Account? staff = existing ? await Account(email) : null;
            var invitation = await ApiInvite(client, role, owner.Scope, email);
            var token = api.Invitations.LastToken(email);
            using var anonymous = api.CreateClient();
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/access-invitations")).StatusCode);
            var inspect = await anonymous.PostAsJsonAsync("/api/access-invitations/inspect", new { token });
            Assert.Equal(HttpStatusCode.OK, inspect.StatusCode);
            Assert.Equal(existing, (await inspect.Content.ReadFromJsonAsync<InvitationInspection>(Json))!.AccountExists);
            InvitationAcceptance result;
            if (existing)
            {
                var staffAuth = await ApiLogin(staff!);
                using var staffClient = staffAuth.Client;
                var response = await staffClient.PostAsJsonAsync("/api/access-invitations/accept", new { token });
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                result = (await response.Content.ReadFromJsonAsync<InvitationAcceptance>())!;
                var retry = await staffClient.PostAsJsonAsync("/api/access-invitations/accept", new { token });
                Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
                Assert.Equal(result.AssignmentId, (await retry.Content.ReadFromJsonAsync<InvitationAcceptance>())!.AssignmentId);
            }
            else
            {
                var overrideEmail = await anonymous.PostAsJsonAsync("/api/access-invitations/accept/register", new { token, email = "attacker@example.test", password = Password, displayName = "Staff" });
                Assert.Equal(HttpStatusCode.BadRequest, overrideEmail.StatusCode);
                var response = await anonymous.PostAsJsonAsync("/api/access-invitations/accept/register", new { token, password = Password, displayName = "Staff", phone = "0900000000" });
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
                result = (await response.Content.ReadFromJsonAsync<InvitationAcceptance>())!;
                await using var db = fixture.CreateContext();
                staff = await db.Accounts.SingleAsync(a => a.AccountId == result.AccountId);
                Assert.Equal(email, staff.Email);
            }

            Assert.Equal(!existing, result.AccountCreated);
            var access = await ApiLogin(staff!);
            using var accessClient = access.Client;
            var permissions = await accessClient.GetFromJsonAsync<EffectivePermissions>($"/api/accounts/me/permissions?scopeType={owner.Scope.Type}&scopeId={owner.Scope.Id}", Json);
            Assert.Contains("iam.roles.read", permissions!.Permissions);
            Assert.Empty((await accessClient.GetFromJsonAsync<EffectivePermissions>($"/api/accounts/me/permissions?scopeType={owner.Scope.Type}&scopeId={Guid.NewGuid()}", Json))!.Permissions);
            Assert.Equal(HttpStatusCode.Forbidden, (await accessClient.GetAsync("/api/admin/accounts")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/accounts")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/access-invitations/{invitation.InvitationId}")).StatusCode);
            Assert.Single((await client.GetFromJsonAsync<Page<InvitationView>>($"/api/access-invitations?targetScopeType={owner.Scope.Type}&targetScopeId={owner.Scope.Id}", Json))!.Items);
            Assert.DoesNotContain(api.Logs.Entries, e => e.Contains(token));
        }
    }

    private async Task AssertResendInvalidatesTokenAndRevalidatesInviter()
    {
        var owner = await UserWithRole("ASSOCIATION_ADMIN");
        var role = await CustomRole(owner, "iam.roles.read");
        var auth = await ApiLogin(owner.Account, true);
        using var client = auth.Client;
        var email = $"{Guid.NewGuid():N}@example.test";
        var original = await ApiInvite(client, role, owner.Scope, email);
        var oldToken = api.Invitations.LastToken(email);
        api.Clock.Advance(TimeSpan.FromMinutes(5));
        var resend = await client.PostAsJsonAsync($"/api/access-invitations/{original.InvitationId}/resend", new { version = 0 });
        Assert.Equal(HttpStatusCode.Created, resend.StatusCode);
        var token = api.Invitations.LastToken(email);
        Assert.NotEqual(oldToken, token);
        using var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("/api/access-invitations/inspect", new { token = oldToken })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anonymous.PostAsJsonAsync("/api/access-invitations/inspect", new { token })).StatusCode);
        await using (var db = fixture.CreateContext())
        {
            var grant = await db.AccountRoleAssignments.SingleAsync(a => a.AccountId == owner.Account.AccountId);
            grant.Status = RoleAssignmentStatus.REVOKED;
            grant.RevokedAt = api.Clock.GetUtcNow();
            await db.SaveChangesAsync();
        }

        var accept = await anonymous.PostAsJsonAsync("/api/access-invitations/accept/register", new { token, password = Password, displayName = "Staff" });
        Assert.Equal(HttpStatusCode.Forbidden, accept.StatusCode);
        Assert.Equal("INVITATION_NO_LONGER_AUTHORIZED", await Error(accept));
        await using var verify = fixture.CreateContext();
        Assert.False(await verify.Accounts.AnyAsync(a => a.Email == email));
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
        var response = await admin.PostAsJsonAsync($"/api/admin/accounts/{target.Account.AccountId}/{action}", new { version = detail.Account.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var changed = (await response.Content.ReadFromJsonAsync<AdminAccountView>(Json))!;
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

        var restored = await admin.PostAsJsonAsync($"/api/admin/accounts/{target.Account.AccountId}/{restore}", new { version = changed.Version });
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        var nextLogin = await ApiLogin(target.Account);
        nextLogin.Client.Dispose();
        // Restoring the account never resurrects credentials for the old session.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = login.Tokens.RefreshToken })).StatusCode);

        var list = await admin.GetFromJsonAsync<Page<AdminAccountView>>("/api/admin/accounts?pageSize=1", Json);
        Assert.Single(list!.Items);
    }
}
