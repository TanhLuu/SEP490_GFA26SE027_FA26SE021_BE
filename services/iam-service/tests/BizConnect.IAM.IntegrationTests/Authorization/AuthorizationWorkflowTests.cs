using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Accounts;
using BizConnect.IAM.IntegrationTests.Fixtures;
using BizConnect.IAM.IntegrationTests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OtpNet;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Authorization;
[Trait("Category", "Persistence")]
public sealed partial class AuthorizationWorkflowTests : IAsyncLifetime
{
    private readonly PostgresFixture fixture = new();
    private AccountApiFactory api = null!;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };
    private const string Password = "AuthorizationPass42!";
    public async Task InitializeAsync()
    {
        await fixture.InitializeAsync();
        api = new(fixture, authorizationSeed: true);
        using var client = api.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await api.DisposeAsync();
        await fixture.DisposeAsync();
    }

    private async Task<T> Service<T>(Func<IServiceProvider, Task<T>> action)
    {
        using var scope = api.Services.CreateScope();
        return await action(scope.ServiceProvider);
    }

    private async Task Seed() => await Service(async sp =>
    {
        await sp.GetRequiredService<IAuthorizationSeeder>().SeedAsync();
        return true;
    });
    private async Task<Account> Account()
    {
        await using var db = fixture.CreateContext();
        var account = TestData.Account();
        account.EmailVerifiedAt = api.Clock.GetUtcNow();
        db.Accounts.Add(account);
        db.AccountSecurityStates.Add(new() { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = api.Clock.GetUtcNow() });
        await db.SaveChangesAsync();
        return account;
    }

    private async Task<Session> Session(Account account, bool mfa = false)
    {
        await using var db = fixture.CreateContext();
        var session = TestData.Session(account.AccountId);
        var now = api.Clock.GetUtcNow();
        session.CreatedAt = now;
        session.LastSeenAt = now;
        session.IdleExpiresAt = now.AddHours(1);
        session.AbsoluteExpiresAt = now.AddDays(1);
        session.MfaVerifiedAt = mfa ? now : null;
        db.Sessions.Add(session);
        db.RefreshTokens.Add(TestData.RefreshToken(session.SessionId));
        await db.SaveChangesAsync();
        return session;
    }

    private Task<AssignmentView> GrantSystem(Account account, string code, Scope scope) => Service(sp => sp.GetRequiredService<ISystemRoleAssignmentService>().GrantAsync(new(account.AccountId, code, scope.Type, scope.Id, RoleGrantSourceType.DOMAIN_EVENT)));
    private sealed record Actor(Guid AccountId, Guid SessionId) : ICurrentAccount
    {
        public bool IsAuthenticated => true;
    }

    private async Task<T> As<T>(Account account, Session session, Func<RoleManagementService, Task<T>> work)
    {
        using var scope = api.Services.CreateScope();
        var sp = scope.ServiceProvider;
        return await work(new(sp.GetRequiredService<IAuthorizationStore>(), sp.GetRequiredService<IAccountLifecycleStore>(), sp.GetRequiredService<IScopedAuthorizationService>(), new Actor(account.AccountId, session.SessionId), sp.GetRequiredService<ScopeRules>(), api.Clock));
    }

    private async Task<(Account Account, Session Session, Scope Scope)> Admin(string code = "ASSOCIATION_ADMIN")
    {
        var account = await Account();
        var target = new Scope(code == "SUPER_ADMIN" ? ScopeType.PLATFORM : code == "BUSINESS_OWNER" ? ScopeType.COMPANY : ScopeType.TENANT, code == "SUPER_ADMIN" ? null : Guid.NewGuid());
        await GrantSystem(account, code, target);
        return (account, await Session(account, code != "BUSINESS_OWNER"), target);
    }

    private Task<RoleView> Create((Account Account, Session Session, Scope Scope) actor, string code = "STAFF") => As(actor.Account, actor.Session, s => s.CreateAsync(new() { Code = code, Name = "Staff", OwnerScopeType = actor.Scope.Type == ScopeType.COMPANY ? OwnerScopeType.COMPANY : OwnerScopeType.TENANT, OwnerScopeId = actor.Scope.Id }));
    private Task<RoleView> Permissions((Account Account, Session Session, Scope Scope) actor, RoleView role, params string[] codes) => As(actor.Account, actor.Session, s => s.ReplacePermissionsAsync(role.RoleId, new() { Version = role.Version, PermissionCodes = codes.ToList() }));
    /// <summary>Puts a CUSTOM role assignment in place for a scenario; in the product Staff get roles only via api/staff-accounts.</summary>
    private Task<AssignmentView> Grant((Account Account, Session Session, Scope Scope) actor, RoleView role, Account staff, Scope? target = null) =>
        Assign(staff.AccountId, role.RoleId, target ?? actor.Scope);
    private async Task<AssignmentView> Assign(Guid accountId, Guid roleId, Scope scope)
    {
        await using var db = fixture.CreateContext();
        var now = api.Clock.GetUtcNow();
        var row = new AccountRoleAssignment { AssignmentId = Guid.NewGuid(), AccountId = accountId, RoleId = roleId, TargetScopeType = scope.Type,
            TargetScopeId = scope.Id, Status = RoleAssignmentStatus.ACTIVE, GrantSourceType = RoleGrantSourceType.MANUAL, EffectiveFrom = now, CreatedAt = now };
        db.AccountRoleAssignments.Add(row);
        await db.SaveChangesAsync();
        return ScopeRules.View(row);
    }
    private async Task<T> AsStaffAdmin<T>(Account account, Session session, Func<StaffAccountService, Task<T>> work)
    {
        using var scope = api.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var store = sp.GetRequiredService<IAuthorizationStore>();
        var authorization = sp.GetRequiredService<IScopedAuthorizationService>();
        return await work(new(store, sp.GetRequiredService<IAccountLifecycleStore>(),
            new StaffDelegationValidator(store, authorization, sp.GetRequiredService<ScopeRules>(), api.Clock), authorization,
            new Actor(account.AccountId, session.SessionId), sp.GetRequiredService<IStaffWelcomeMessageSender>(),
            sp.GetRequiredService<IPasswordHasher>(), sp.GetRequiredService<PasswordPolicy>(), api.Clock));
    }
    private static CreateStaffAccountRequest NewStaff(RoleView role, Scope scope, string? email = null) => new()
    { Email = email ?? $"{Guid.NewGuid():N}@example.test", DisplayName = "Staff", RoleId = role.RoleId, TargetScopeType = scope.Type, TargetScopeId = scope.Id!.Value };
    private Task<AuthorizationDecision> Can(Account account, Session session, Scope scope, string permission = "iam.roles.read") => Service(sp => sp.GetRequiredService<IScopedAuthorizationService>().AuthorizeAsync(account.AccountId, session.SessionId, permission, scope));
    private static async Task<IamException> Reject(Func<Task> work, string? code = null)
    {
        var error = await Assert.ThrowsAsync<IamException>(work);
        if (code is not null)
            Assert.Equal(code, error.Code);
        return error;
    }

    private async Task AssertActorCannotDelegateUnownedAuthority()
    {
        var admin = await Admin();
        var manager = await Account();
        var session = await Session(manager);
        var limited = await Permissions(admin, await Create(admin, "LIMITED"), "iam.roles.read", "iam.role_assignments.manage");
        await Grant(admin, limited, manager);
        var strong = await Permissions(admin, await Create(admin, "STRONG"), "iam.permissions.read");
        await Reject(() => As(manager, session, s => s.ReplacePermissionsAsync(strong.RoleId, new() { Version = strong.Version, PermissionCodes = new() { "iam.permissions.read" } })), "FORBIDDEN");
        await Reject(() => AsStaffAdmin(manager, session, s => s.CreateAsync(NewStaff(strong, admin.Scope))), "ASSOCIATION_ADMIN_REQUIRED");
    }

    private async Task<RegisteredAccount> Register()
    {
        using var client = api.CreateClient();
        var email = $"{Guid.NewGuid():N}@example.test";
        var response = await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password, displayName = "RBAC test" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var account = (await response.Content.ReadFromJsonAsync<RegisteredAccount>())!;
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/verify-email", new { token = api.Sender.LastToken(email, AccountActionTokenPurpose.EMAIL_VERIFICATION) })).StatusCode);
        return account;
    }

    private async Task<HttpClient> Login(RegisteredAccount account, bool mandatory = false)
    {
        var client = api.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { account.Email, password = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        TokenPair pair;
        if (mandatory)
        {
            var challenge = (await response.Content.ReadFromJsonAsync<MfaChallengeResult>())!;
            var setupResponse = await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/setup", new { challengeToken = challenge.MfaChallengeToken });
            Assert.Equal(HttpStatusCode.OK, setupResponse.StatusCode);
            var setup = (await setupResponse.Content.ReadFromJsonAsync<MfaSetupResult>())!;
            var code = new Totp(Base32Encoding.ToBytes(setup.ManualKey)).ComputeTotp(api.Clock.GetUtcNow().UtcDateTime);
            var completed = await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/confirm", new { challengeToken = challenge.MfaChallengeToken, setup.FactorId, code });
            Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
            pair = (await completed.Content.ReadFromJsonAsync<MfaEnrollmentResult>())!.Tokens;
        }
        else
            pair = (await response.Content.ReadFromJsonAsync<TokenPair>())!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", pair.AccessToken);
        return client;
    }

    [Fact]
    [Trait("Suite", "API")]
    public async Task Association_role_workflow_enforces_delegation_live_revocation_and_idor()
    {
        const string code = "ASSOCIATION_ADMIN";
        await AssertActorCannotDelegateUnownedAuthority();
        await AssertSuperAdminScopes();
        await AssertLegacyStaffCannotManageDefinitionsButCanManageStaff();

        using var anonymous = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/permissions")).StatusCode);
        var registered = await Register();
        var staff = await Register();
        var target = new Scope(code == "ASSOCIATION_ADMIN" ? ScopeType.TENANT : ScopeType.COMPANY, Guid.NewGuid());
        await Service(sp => sp.GetRequiredService<ISystemRoleAssignmentService>().GrantAsync(new(registered.AccountId, code, target.Type, target.Id, RoleGrantSourceType.DOMAIN_EVENT)));
        using var client = await Login(registered, code == "ASSOCIATION_ADMIN");
        using var staffClient = await Login(staff);
        var query = $"?scopeType={target.Type}&scopeId={target.Id}";
        var catalog = await client.GetFromJsonAsync<PermissionView[]>("/api/permissions" + query, Json);
        Assert.Equal(IamAuthorizationCatalog.Permissions.Count(p => p.CustomAssignable && p.Scopes.Contains(target.Type) && !ScopeRules.RoleDefinitionPermission(p.Code)), catalog!.Length);
        Assert.All(catalog, p => Assert.True(p.IsCustomAssignable));
        Assert.DoesNotContain(catalog, p => ScopeRules.RoleDefinitionPermission(p.Code));
        var owner = code == "ASSOCIATION_ADMIN" ? "TENANT" : "COMPANY";
        var create = await client.PostAsJsonAsync("/api/roles", new { code = "STAFF", name = "Staff", ownerScopeType = owner, ownerScopeId = target.Id });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var role = (await create.Content.ReadFromJsonAsync<RoleView>(Json))!;
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/roles/{role.RoleId}")).StatusCode);
        var update = await client.PatchAsJsonAsync($"/api/roles/{role.RoleId}", new { name = "Staff updated", version = role.Version });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        role = (await update.Content.ReadFromJsonAsync<RoleView>(Json))!;
        var set = await client.PutAsJsonAsync($"/api/roles/{role.RoleId}/permissions", new { permissionCodes = new[] { "iam.roles.read" }, version = role.Version });
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        role = (await set.Content.ReadFromJsonAsync<RoleView>(Json))!;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/roles/{role.RoleId}/deactivate", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/roles/{role.RoleId}/deactivate", new { version = role.Version - 1 })).StatusCode);
        Assert.Equal(role, await client.GetFromJsonAsync<RoleView>($"/api/roles/{role.RoleId}", Json));
        var rolePage = $"/api/roles?ownerScopeType={owner}&ownerScopeId={target.Id}";
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(rolePage + "&page=1&pageSize=100")).StatusCode);
        foreach (var (page, size) in new[] { (0, 20), (1, 101), (100001, 20), (1, 0) })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(rolePage + $"&page={page}&pageSize={size}")).StatusCode);
        Assert.Single((await client.GetFromJsonAsync<Page<RoleView>>($"/api/roles?ownerScopeType={owner}&ownerScopeId={target.Id}", Json))!.Items);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/roles", new { code = "OTHER", name = "Other", ownerScopeType = owner, ownerScopeId = Guid.NewGuid() })).StatusCode);
        var assignment = await Assign(staff.AccountId, role.RoleId, target);
        Assert.Contains("iam.roles.read", (await staffClient.GetFromJsonAsync<EffectivePermissions>("/api/accounts/me/permissions" + query, Json))!.Permissions);
        if (code == "ASSOCIATION_ADMIN") {
            var adminDiscovery = (await client.GetFromJsonAsync<EffectivePermissions>("/api/accounts/me/tenant-access", Json))!;
            Assert.Equal(target.Id,adminDiscovery.ScopeId);Assert.Equal(ScopeType.TENANT,adminDiscovery.ScopeType);
            Assert.Contains(adminDiscovery.Roles,x=>x.Code=="ASSOCIATION_ADMIN"&&x.Type=="SYSTEM");
            staffClient.DefaultRequestHeaders.Add("X-Tenant",Guid.NewGuid().ToString());
            staffClient.DefaultRequestHeaders.Add("X-Role","SUPER_ADMIN");
            var discovery=(await staffClient.GetFromJsonAsync<EffectivePermissions>("/api/accounts/me/tenant-access?tenantId="+Guid.NewGuid(),Json))!;
            Assert.Equal(target.Id,discovery.ScopeId);Assert.Contains(discovery.Roles,x=>x.Code==role.Code&&x.Type=="CUSTOM");
            Assert.Contains("iam.roles.read",discovery.Permissions);
        }
        Assert.Empty((await staffClient.GetFromJsonAsync<EffectivePermissions>($"/api/accounts/me/permissions?scopeType={target.Type}&scopeId={Guid.NewGuid()}", Json))!.Permissions);
        var other = await Admin(code);
        var otherRole = await Create(other);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/roles/{otherRole.RoleId}")).StatusCode);
        var otherAssignment = await Grant(other, otherRole, await Account());
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"/api/role-assignments/{otherAssignment.AssignmentId}/revoke", new { version = 0 })).StatusCode);
        await using (var db = fixture.CreateContext())
        {
            var systemId = (await db.Roles.SingleAsync(r => r.Code == code)).RoleId;
            var forbidden = await client.PostAsJsonAsync($"/api/staff-accounts/{staff.AccountId}/reinstate", new { roleId = systemId, targetScopeType = target.Type.ToString(), targetScopeId = target.Id });
            Assert.Contains(forbidden.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
        }

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/role-assignments/{assignment.AssignmentId}/revoke", new { version = assignment.Version, reason = "Removed" })).StatusCode);
        Assert.Empty((await staffClient.GetFromJsonAsync<EffectivePermissions>("/api/accounts/me/permissions" + query, Json))!.Permissions);
        Assert.Equal(HttpStatusCode.NoContent,(await staffClient.GetAsync("/api/accounts/me/tenant-access")).StatusCode);
        var again = await client.PostAsJsonAsync($"/api/staff-accounts/{staff.AccountId}/reinstate", new { role.RoleId, targetScopeType = target.Type.ToString(), targetScopeId = target.Id });
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/roles/{role.RoleId}/deactivate", new { version = role.Version })).StatusCode);
        Assert.Empty((await staffClient.GetFromJsonAsync<EffectivePermissions>("/api/accounts/me/permissions" + query, Json))!.Permissions);
        Assert.Equal(HttpStatusCode.NoContent,(await staffClient.GetAsync("/api/accounts/me/tenant-access")).StatusCode);
        var reactivate = await client.PostAsJsonAsync($"/api/roles/{role.RoleId}/activate", new { version = role.Version + 1 });
        Assert.Equal(HttpStatusCode.OK, reactivate.StatusCode);
        await using (var db = fixture.CreateContext())
        {
            (await db.Permissions.SingleAsync(p => p.Code == "iam.roles.read")).Status = PermissionStatus.INACTIVE;
            await db.SaveChangesAsync();
        }

        Assert.Empty((await staffClient.GetFromJsonAsync<EffectivePermissions>("/api/accounts/me/permissions" + query, Json))!.Permissions);
        Assert.Equal(HttpStatusCode.NoContent,(await staffClient.GetAsync("/api/accounts/me/tenant-access")).StatusCode);
    }
}
