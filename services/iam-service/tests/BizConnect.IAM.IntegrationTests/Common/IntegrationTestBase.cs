using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using OtpNet;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Common;

[Collection(TestCollection.Name)]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    private readonly PostgreSqlFixture fixture;
    protected IntegrationWebApplicationFactory Factory { get; }
    protected HttpClient Client { get; }
    protected const string Password = "IntegrationP1!";
    protected IntegrationTestBase(PostgreSqlFixture fixture)
    { this.fixture = fixture; Factory = new(fixture); Client = Factory.CreateClient(); }
    public async Task InitializeAsync() => await fixture.ResetAsync();
    public async Task DisposeAsync() { Client.Dispose(); await Factory.DisposeAsync(); }
    protected async Task<Account> SeedAccountAsync(bool verified = true)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var account = new Account { AccountId = Guid.NewGuid(), Email = Guid.NewGuid().ToString("N") + "@integration.test",
            DisplayName = "Integration account", Status = AccountStatus.ACTIVE, EmailVerifiedAt = verified ? now : null,
            CreatedAt = now, UpdatedAt = now, StatusChangedAt = now };
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        db.Accounts.Add(account);
        db.PasswordCredentials.Add(new PasswordCredential { AccountId = account.AccountId,
            PasswordHash = hasher.HashPassword(Password), Algorithm = hasher.Algorithm, PasswordChangedAt = now });
        db.AccountSecurityStates.Add(new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now });
        await db.SaveChangesAsync();
        return account;
    }
    protected async Task<Role> AssignAsync(Account account, Guid tenant, bool custom, bool support = false)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var code = custom ? "STAFF_" + Guid.NewGuid().ToString("N")[..8] : "ASSOCIATION_ADMIN";
        // Custom role names are unique within an association.
        var role = new Role { RoleId = Guid.NewGuid(), Code = code,
            Name = "Integration role " + code, RoleType = custom ? RoleType.CUSTOM : RoleType.SYSTEM,
            OwnerScopeType = custom ? OwnerScopeType.TENANT : OwnerScopeType.PLATFORM, OwnerScopeId = custom ? tenant : null,
            Status = RoleStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
        db.Roles.Add(role);
        db.AccountRoleAssignments.Add(new AccountRoleAssignment { AssignmentId = Guid.NewGuid(), AccountId = account.AccountId,
            RoleId = role.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant,
            Status = RoleAssignmentStatus.ACTIVE, GrantSourceType = RoleGrantSourceType.MANUAL, EffectiveFrom = now, CreatedAt = now });
        if (support)
        {
            var permission = db.Permissions.Local.SingleOrDefault(x => x.Code == "TENANT_SUPPORT_READ")
                ?? db.Permissions.SingleOrDefault(x => x.Code == "TENANT_SUPPORT_READ");
            if (permission is null) { permission = new Permission { PermissionId = Guid.NewGuid(), Code = "TENANT_SUPPORT_READ",
                Name = "Read support", ServiceName = "platform-tenant-service", Status = PermissionStatus.ACTIVE, CreatedAt = now }; db.Permissions.Add(permission); }
            db.RolePermissions.Add(new RolePermission { RoleId = role.RoleId, PermissionId = permission.PermissionId, GrantedAt = now });
        }
        await db.SaveChangesAsync();
        return role;
    }
    protected Task<HttpResponseMessage> LoginAsync(Account account, string? password = null, string? channel = null) =>
        Client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = account.Email, Password = password ?? Password, Channel = channel });
    protected async Task<TokenPair> SignInAsync(Account account)
    {
        using var response = await LoginAsync(account);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TokenPair>())!;
    }
    protected async Task<HttpResponseMessage> SendAsync(TokenPair session, HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body, body.GetType()) };
        request.Headers.Authorization = new("Bearer", session.AccessToken);
        return await Client.SendAsync(request);
    }
    /// <summary>Signs in with the password and returns the challenge of the expected second step.</summary>
    protected async Task<string> ChallengeAsync(Account account, string status, string? password = null)
    {
        using var response = await LoginAsync(account, password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(status, body.RootElement.GetProperty("authenticationStatus").GetString());
        return body.RootElement.GetProperty("mfaChallengeToken").GetString()!;
    }
    protected async Task<(MfaEnrollmentResult Enrollment, string Key)> EnrollAsync(Account account)
    {
        var challenge = await ChallengeAsync(account, "MFA_ENROLLMENT_REQUIRED");
        using var setup = await Client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/setup", new MfaEnrollRequest { ChallengeToken = challenge });
        Assert.Equal(HttpStatusCode.OK, setup.StatusCode);
        var factor = (await setup.Content.ReadFromJsonAsync<MfaSetupResult>())!;
        using var confirm = await Client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/confirm",
            new MfaEnrollConfirmRequest { ChallengeToken = challenge, FactorId = factor.FactorId, Code = AppCode(factor.ManualKey) });
        Assert.True(confirm.IsSuccessStatusCode, await confirm.Content.ReadAsStringAsync());
        return ((await confirm.Content.ReadFromJsonAsync<MfaEnrollmentResult>())!, factor.ManualKey);
    }
    /// <summary>The code an authenticator app shows for the key at the time of the test clock.</summary>
    protected string AppCode(string key) => new Totp(Base32Encoding.ToBytes(key)).ComputeTotp(Factory.Clock.GetUtcNow().UtcDateTime);
    protected static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
    }
}
