using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Common;

[Collection(TestCollection.Name)]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    private readonly PostgreSqlFixture fixture;
    protected IntegrationWebApplicationFactory Factory { get; }
    protected HttpClient Client { get; }
    protected const string Password = "IntegrationPass1!";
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
    protected static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
    }
}
