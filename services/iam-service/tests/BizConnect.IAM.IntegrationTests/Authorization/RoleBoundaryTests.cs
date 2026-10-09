using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Authorization;

public sealed partial class AuthorizationWorkflowTests
{
    private async Task AssertLegacyStaffCannotManageDefinitionsButCanManageStaff()
    {
        var admin = await Admin();
        var registered = await Register();
        await using var setup = fixture.CreateContext();
        var manager = await setup.Accounts.SingleAsync(a => a.AccountId == registered.AccountId);
        var managerRole = await Permissions(admin, await Create(admin, "ASSOCIATION_MANAGER"),
            "iam.roles.read", "iam.role_assignments.read", "iam.role_assignments.manage",
            "iam.access_invitations.read", "iam.access_invitations.manage");
        await Grant(admin, managerRole, manager);
        // Simulate old mappings without using the public delegation API, which now refuses them.
        foreach (var code in new[] { "iam.roles.manage", "iam.role_permissions.manage" })
        {
            var permission = await setup.Permissions.SingleAsync(p => p.Code == code);
            setup.RolePermissions.Add(new() { RoleId = managerRole.RoleId, PermissionId = permission.PermissionId, GrantedAt = api.Clock.GetUtcNow() });
            await Reject(() => Permissions(admin, managerRole, code), "PERMISSION_NOT_ASSIGNABLE");
        }
        await setup.SaveChangesAsync();
        var viewer = await Permissions(admin, await Create(admin, "MANAGED_VIEWER"), "iam.roles.read");
        using var client = await Login(registered);
        var query = $"?scopeType=TENANT&scopeId={admin.Scope.Id}";
        var effective = (await client.GetFromJsonAsync<EffectivePermissions>("/api/accounts/me/permissions" + query, Json))!;
        Assert.DoesNotContain("iam.roles.manage", effective.Permissions);
        Assert.DoesNotContain("iam.role_permissions.manage", effective.Permissions);
        Assert.Contains("iam.access_invitations.manage", effective.Permissions);
        Assert.Contains("iam.role_assignments.manage", effective.Permissions);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/roles/{viewer.RoleId}")).StatusCode);
        await using var before = fixture.CreateContext();
        var events = await before.OutboxMessages.CountAsync();
        var roles = await before.Roles.CountAsync();
        var mappings = await before.RolePermissions.CountAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/roles",
            new { code = "STAFF_CANNOT_CREATE", name = "Denied", ownerScopeType = "TENANT", ownerScopeId = admin.Scope.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PatchAsJsonAsync($"/api/roles/{viewer.RoleId}",
            new { name = "Denied", version = viewer.Version })).StatusCode);
        foreach (var action in new[] { "activate", "deactivate" })
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/roles/{viewer.RoleId}/{action}", new { version = viewer.Version })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/roles/{viewer.RoleId}/permissions",
            new { permissionCodes = Array.Empty<string>(), version = viewer.Version })).StatusCode);
        await using var after = fixture.CreateContext();
        Assert.Equal(events, await after.OutboxMessages.CountAsync());
        Assert.Equal(roles, await after.Roles.CountAsync());
        Assert.Equal(mappings, await after.RolePermissions.CountAsync());
        Assert.Equal(viewer, await client.GetFromJsonAsync<RoleView>($"/api/roles/{viewer.RoleId}", Json));

        // A delegated Association manager can still grant/revoke or invite to an existing, weaker staff role.
        var recipient = await Register();
        await Reject(() => As(admin.Account, admin.Session, s => s.GrantAsync(new()
            { AccountId = recipient.AccountId, RoleId = managerRole.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = admin.Scope.Id })), "PERMISSION_NOT_ASSIGNABLE");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/access-invitations", new
            { inviteeEmail = recipient.Email, managerRole.RoleId, targetScopeType = "TENANT", targetScopeId = admin.Scope.Id })).StatusCode);
        var granted = await client.PostAsJsonAsync("/api/role-assignments", new
            { recipient.AccountId, viewer.RoleId, targetScopeType = "TENANT", targetScopeId = admin.Scope.Id });
        Assert.Equal(HttpStatusCode.Created, granted.StatusCode);
        var assignment = (await granted.Content.ReadFromJsonAsync<AssignmentView>(Json))!;
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/role-assignments/{assignment.AssignmentId}/revoke",
            new { version = assignment.Version, reason = "Manager workflow" })).StatusCode);
        var invitation = await client.PostAsJsonAsync("/api/access-invitations", new
            { inviteeEmail = recipient.Email, viewer.RoleId, targetScopeType = "TENANT", targetScopeId = admin.Scope.Id });
        Assert.Equal(HttpStatusCode.Created, invitation.StatusCode);
        using var recipientClient = await Login(recipient);
        Assert.Equal(HttpStatusCode.OK, (await recipientClient.PostAsJsonAsync("/api/access-invitations/accept",
            new { token = api.Invitations.LastToken(recipient.Email) })).StatusCode);
        var foreign = await Admin();
        var foreignRole = await Permissions(foreign, await Create(foreign, "FOREIGN_VIEWER"), "iam.roles.read");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/access-invitations", new
            { inviteeEmail = recipient.Email, foreignRole.RoleId, targetScopeType = "TENANT", targetScopeId = foreign.Scope.Id })).StatusCode);
    }

    [Fact]
    public async Task SuperAdmin_can_view_all_system_definitions_and_permissions_but_cannot_mutate_them()
    {
        var super = await Admin("SUPER_ADMIN");
        var page = await As(super.Account, super.Session, s => s.ListAsync(OwnerScopeType.PLATFORM, null));
        Assert.Equal(new[] { "ASSOCIATION_ADMIN", "BUSINESS_OWNER", "SUPER_ADMIN" }, page.Items.Select(x => x.Code).Order().ToArray());
        foreach (var role in page.Items)
        {
            Assert.Equal("SYSTEM", role.RoleType);
            Assert.Equal(role, await As(super.Account, super.Session, s => s.GetAsync(role.RoleId)));
            await As(super.Account, super.Session, s => s.GetRolePermissionsAsync(role.RoleId));
            await Reject(() => As(super.Account, super.Session, s => s.UpdateAsync(role.RoleId, new() { Version = role.Version, Name = "Cannot edit" })), "SYSTEM_ROLE_IMMUTABLE");
            await Reject(() => As(super.Account, super.Session, s => s.SetActiveAsync(role.RoleId, new() { Version = role.Version }, false)), "SYSTEM_ROLE_IMMUTABLE");
            await Reject(() => As(super.Account, super.Session, s => s.ReplacePermissionsAsync(role.RoleId, new() { Version = role.Version, PermissionCodes = [] })), "SYSTEM_ROLE_IMMUTABLE");
        }
    }
    private async Task AssertSuperAdminAndUnitScopes()
    {
        var super = await Admin("SUPER_ADMIN");
        var owner = await Admin();
        var foreign = await Admin();
        foreach (var tenant in new[] { owner.Scope, foreign.Scope })
        {
            var role = await Create((super.Account, super.Session, tenant), "PLATFORM_MANAGED");
            role = await Permissions(super, role, "iam.roles.read");
            Assert.Equal(role.RoleId, (await As(super.Account, super.Session, s => s.GetAsync(role.RoleId))).RoleId);
            role = await As(super.Account, super.Session, s => s.UpdateAsync(role.RoleId, new() { Version = role.Version, Name = "Managed" }));
            role = await As(super.Account, super.Session, s => s.SetActiveAsync(role.RoleId, new() { Version = role.Version }, false));
            await As(super.Account, super.Session, s => s.SetActiveAsync(role.RoleId, new() { Version = role.Version }, true));
            if (tenant == foreign.Scope)
            {
                await Reject(() => As(owner.Account, owner.Session, s => s.GetAsync(role.RoleId)), "RESOURCE_NOT_FOUND");
                await Reject(() => As(owner.Account, owner.Session, s => s.UpdateAsync(role.RoleId, new() { Version = 3, Name = "Foreign" })), "RESOURCE_NOT_FOUND");
                await Reject(() => As(owner.Account, owner.Session, s => s.ListAsync(OwnerScopeType.TENANT, tenant.Id)), "FORBIDDEN");
            }
        }
        foreach (var invalid in new[] { OwnerScopeType.PLATFORM, OwnerScopeType.COMPANY })
            await Reject(() => As(super.Account, super.Session, s => s.CreateAsync(new() { Code = "INVALID", Name = "Invalid", OwnerScopeType = invalid, OwnerScopeId = invalid == OwnerScopeType.PLATFORM ? null : Guid.NewGuid() })), "INVALID_ROLE_OWNER_SCOPE");
        var unit = Guid.NewGuid();
        var staff = await Account();
        // This permission supports both TENANT and UNIT; role-read itself is not UNIT-compatible.
        var unitRole = await Permissions(owner, await Create(owner, "UNIT_STAFF"), "iam.role_assignments.read");
        async Task<AssignmentView> GrantUnit(Guid target)
        {
            using var scope = api.Services.CreateScope();
            var sp = scope.ServiceProvider;
            var rules = new ScopeRules(new Relationships(owner.Scope.Id!.Value, unit));
            var auth = new ScopedAuthorizationService(sp.GetRequiredService<IAuthorizationStore>(), rules, api.Clock, sp.GetRequiredService<IMfaRequirementEvaluator>());
            var service = new RoleManagementService(sp.GetRequiredService<IAuthorizationStore>(), sp.GetRequiredService<IAccountLifecycleStore>(), auth,
                new Actor(owner.Account.AccountId, owner.Session.SessionId), rules, api.Clock);
            return await service.GrantAsync(new() { AccountId = staff.AccountId, RoleId = unitRole.RoleId, TargetScopeType = ScopeType.UNIT, TargetScopeId = target });
        }
        await Reject(() => GrantUnit(Guid.NewGuid()), "FORBIDDEN");
        var grant = await GrantUnit(unit);
        Assert.Equal(ScopeType.UNIT, grant.TargetScopeType);
        Assert.True((await Can(staff, await Session(staff), new(ScopeType.UNIT, unit), "iam.role_assignments.read")).Allowed);
        await using var db = fixture.CreateContext();
        Assert.False(await db.Roles.AnyAsync(r => r.RoleType == RoleType.CUSTOM && r.OwnerScopeType != OwnerScopeType.TENANT));
    }

    [Fact, Trait("Suite", "API")]
    public async Task Business_owner_is_company_system_only_and_cannot_manage_association_staff()
    {
        var registered = await Register();
        var company = new Scope(ScopeType.COMPANY, Guid.NewGuid());
        var grant = await Service(sp => sp.GetRequiredService<ISystemRoleAssignmentService>().GrantAsync(new(registered.AccountId, "BUSINESS_OWNER", company.Type, company.Id, RoleGrantSourceType.DOMAIN_EVENT)));
        using var client = await Login(registered);
        var own = await client.GetFromJsonAsync<EffectivePermissions>($"/api/accounts/me/permissions?scopeType=COMPANY&scopeId={company.Id}", Json);
        Assert.Contains(own!.Roles, r => r.Code == "BUSINESS_OWNER");
        Assert.DoesNotContain(own.Permissions, p => p.EndsWith(".manage") || p.StartsWith("iam.access_invitations."));
        Assert.Empty((await client.GetFromJsonAsync<EffectivePermissions>($"/api/accounts/me/permissions?scopeType=COMPANY&scopeId={Guid.NewGuid()}", Json))!.Roles);
        var association = await Admin();
        var role = await Create(association);
        var target = await Account();
        await using var before = fixture.CreateContext();
        var counts = new[] { await before.Roles.CountAsync(), await before.RolePermissions.CountAsync(), await before.AccountRoleAssignments.CountAsync(), await before.AccessInvitations.CountAsync(), await before.OutboxMessages.CountAsync() };
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/roles", new { code = "NO", name = "No", ownerScopeType = "TENANT", ownerScopeId = association.Scope.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/roles", new { code = "NO", name = "No", ownerScopeType = "COMPANY", ownerScopeId = company.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PatchAsJsonAsync($"/api/roles/{role.RoleId}", new { version = role.Version, name = "No" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"/api/roles/{role.RoleId}/deactivate", new { version = role.Version })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"/api/roles/{role.RoleId}/permissions", new { version = role.Version, permissionCodes = new[] { "iam.roles.read" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/role-assignments", new { target.AccountId, role.RoleId, targetScopeType = "TENANT", targetScopeId = association.Scope.Id })).StatusCode);
        foreach (var type in new[] { "TENANT", "COMPANY" })
            Assert.Equal(type == "COMPANY" ? HttpStatusCode.BadRequest : HttpStatusCode.Forbidden,
                (await client.PostAsJsonAsync("/api/access-invitations", new { inviteeEmail = target.Email, role.RoleId, targetScopeType = type, targetScopeId = company.Id })).StatusCode);
        await using var after = fixture.CreateContext();
        Assert.Equal(counts, new[] { await after.Roles.CountAsync(), await after.RolePermissions.CountAsync(), await after.AccountRoleAssignments.CountAsync(), await after.AccessInvitations.CountAsync(), await after.OutboxMessages.CountAsync() });
        await Service(async sp => { await sp.GetRequiredService<ISystemRoleAssignmentService>().RevokeAsync(grant.AssignmentId, RoleGrantSourceType.DOMAIN_EVENT, "Company access ended"); return true; });
        Assert.Empty((await client.GetFromJsonAsync<EffectivePermissions>($"/api/accounts/me/permissions?scopeType=COMPANY&scopeId={company.Id}", Json))!.Permissions);
    }

    [Fact, Trait("Suite", "Infrastructure")]
    public async Task One_active_role_is_global_idempotent_expiry_aware_and_database_enforced_under_races()
    {
        var account = await Account();
        var company = new Scope(ScopeType.COMPANY, Guid.NewGuid());
        var tenant = new Scope(ScopeType.TENANT, Guid.NewGuid());
        var first = await GrantSystem(account, "BUSINESS_OWNER", company);
        Assert.Equal(first.AssignmentId, (await GrantSystem(account, "BUSINESS_OWNER", company)).AssignmentId);
        await Reject(() => GrantSystem(account, "ASSOCIATION_ADMIN", tenant), "ROLE_ALREADY_ASSIGNED");
        await Reject(() => GrantSystem(account, "BUSINESS_OWNER", new(ScopeType.COMPANY, Guid.NewGuid())), "ROLE_ALREADY_ASSIGNED");
        await Service(async sp => { await sp.GetRequiredService<ISystemRoleAssignmentService>().RevokeAsync(first.AssignmentId, RoleGrantSourceType.DOMAIN_EVENT, "Change authority"); return true; });
        var expiring = await Service(sp => sp.GetRequiredService<ISystemRoleAssignmentService>().GrantAsync(new(account.AccountId, "ASSOCIATION_ADMIN", tenant.Type, tenant.Id, RoleGrantSourceType.DOMAIN_EVENT, ExpiresAt: api.Clock.GetUtcNow().AddMinutes(1))));
        await Reject(() => GrantSystem(account, "ASSOCIATION_ADMIN", new(ScopeType.TENANT, Guid.NewGuid())), "ROLE_ALREADY_ASSIGNED");
        api.Clock.Advance(TimeSpan.FromMinutes(2));
        await GrantSystem(account, "BUSINESS_OWNER", company);
        await using (var db = fixture.CreateContext())
            Assert.Equal(RoleAssignmentStatus.EXPIRED, (await db.AccountRoleAssignments.SingleAsync(a => a.AssignmentId == expiring.AssignmentId)).Status);
        var owner = await Admin();
        var staff = await Account();
        var custom = await Create(owner);
        await Grant(owner, custom, staff);
        await Reject(() => GrantSystem(staff, "BUSINESS_OWNER", company), "ROLE_ALREADY_ASSIGNED");
        await Reject(() => Grant(owner, custom, staff), "ROLE_ALREADY_ASSIGNED");
        var racing = await Account();
        async Task<string> Attempt(string code, Scope scope)
        { try { await GrantSystem(racing, code, scope); return "ok"; } catch (IamException e) { return e.Code; } }
        var results = await Task.WhenAll(Attempt("BUSINESS_OWNER", company), Attempt("ASSOCIATION_ADMIN", tenant));
        Assert.Single(results, x => x == "ok"); Assert.Single(results, x => x == "ROLE_ALREADY_ASSIGNED");
        var direct = await Account();
        async Task<string> DirectInsert()
        {
            await using var db = fixture.CreateContext();
            db.AccountRoleAssignments.Add(TestData.Assignment(direct.AccountId, custom.RoleId));
            try { await db.SaveChangesAsync(); return "ok"; }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" } pg) { return pg.ConstraintName!; }
        }
        var raw = await Task.WhenAll(DirectInsert(), DirectInsert());
        Assert.Single(raw, x => x == "ok"); Assert.Contains("ux_account_role_assignment_one_active", raw);
        // Bypass application prechecks to prove the store translates the database guard to the public conflict.
        await Reject(() => Service(sp => sp.GetRequiredService<IAuthorizationStore>().TransactionAsync(ct =>
        { sp.GetRequiredService<IAuthorizationStore>().Add(TestData.Assignment(direct.AccountId, custom.RoleId)); return Task.FromResult(true); }, default)), "ROLE_ALREADY_ASSIGNED");
        await using var verify = fixture.CreateContext();
        Assert.False(await verify.AccountRoleAssignments.Where(a => a.Status == RoleAssignmentStatus.ACTIVE).GroupBy(a => a.AccountId).AnyAsync(g => g.Count() > 1));
    }
}
