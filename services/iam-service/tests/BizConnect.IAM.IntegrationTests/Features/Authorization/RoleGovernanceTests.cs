using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Application.Features.Staff.Commands.ChangeStaffRole;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Common;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Features.Authorization;

[Trait("Flow", "MF01")]
public sealed class RoleGovernanceTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task StaffRoleChange_EndsTheOldAssignmentAndStartsTheNewOneInOneTransaction()
    {
        var staff = await SeedAccountAsync();
        var tenant = Guid.NewGuid();
        var oldRole = await AssignAsync(staff, tenant, custom: true);
        var newRole = await RoleAsync(tenant, "Nhân sự sự kiện");

        var admin = await SeedAccountAsync();
        await AssignAsync(admin, tenant, custom: false, support: true);
        var actor = new TestAdmin(admin.AccountId);
        Guid originalId;
        using (var setup = Factory.Services.CreateScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<IAMDbContext>();
            originalId = await db.AccountRoleAssignments.Where(a => a.AccountId == staff.AccountId)
                .Select(a => a.AssignmentId).SingleAsync();
            var permission = await db.Permissions.SingleAsync(p => p.Code == "TENANT_SUPPORT_READ");
            db.PermissionScopes.Add(new PermissionScope { PermissionId = permission.PermissionId, ScopeType = ScopeType.TENANT });
            db.RolePermissions.Add(new RolePermission { RoleId = newRole.RoleId, PermissionId = permission.PermissionId, GrantedAt = Factory.Clock.GetUtcNow() });
            db.RolePermissions.Add(new RolePermission { RoleId = oldRole.RoleId, PermissionId = permission.PermissionId, GrantedAt = Factory.Clock.GetUtcNow() });
            await db.SaveChangesAsync();
        }

        async Task<AssignmentView> ChangeAsync(Guid roleId)
        {
            using var scope = Factory.Services.CreateScope();
            var services = scope.ServiceProvider;
            var store = services.GetRequiredService<IAuthorizationStore>();
            var accounts = services.GetRequiredService<IAccountLifecycleStore>();
            var delegation = new StaffDelegationValidator(store, actor, new ScopeRules(), Factory.Clock);
            var actions = new StaffActions(accounts, actor, actor, services.GetRequiredService<IStaffWelcomeMessageSender>());
            var handler = new ChangeStaffRoleCommandHandler(store, accounts, delegation, actions, Factory.Clock);
            return await handler.Handle(new(staff.AccountId, new ChangeStaffRoleRequest
            {
                AssignmentId = originalId, RoleId = roleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant, Version = 0
            }), default);
        }

        var result = await ChangeAsync(newRole.RoleId);
        Assert.Equal(0, result.Version);
        var stale = await Assert.ThrowsAsync<IamException>(() => ChangeAsync(oldRole.RoleId));
        Assert.Equal("CONCURRENCY_CONFLICT", stale.Code);

        using var read = Factory.Services.CreateScope();
        var rows = await read.ServiceProvider.GetRequiredService<IAMDbContext>().AccountRoleAssignments.AsNoTracking()
            .Where(a => a.AccountId == staff.AccountId).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Equal(rows.Single(a => a.AssignmentId == originalId).RevokedAt, rows.Single(a => a.AssignmentId == result.AssignmentId).EffectiveFrom);
        Assert.Equal((RoleAssignmentStatus.REVOKED, RoleAssignmentStatus.ACTIVE),
            (rows.Single(a => a.RoleId == oldRole.RoleId).Status, rows.Single(a => a.RoleId == newRole.RoleId).Status));
    }

    [Fact]
    public async Task CustomRoleNames_AreUniquePerAssociationIgnoringCase()
    {
        var tenant = Guid.NewGuid();
        await RoleAsync(tenant, "Nhân sự sự kiện");

        await Assert.ThrowsAsync<DbUpdateException>(() => RoleAsync(tenant, "NHÂN SỰ SỰ KIỆN"));
        Assert.Equal("Nhân sự sự kiện", (await RoleAsync(Guid.NewGuid(), "Nhân sự sự kiện")).Name);
    }

    // Only the caller identity and session authorization are simulated. Tenant ownership and grants use PostgreSQL.
    private sealed record TestAdmin(Guid AccountId) : ICurrentAccount, IScopedAuthorizationService
    {
        public bool IsAuthenticated => true;
        public Guid SessionId { get; } = Guid.NewGuid();
        public Task<AuthorizationDecision> AuthorizeAsync(Guid accountId, Guid sessionId, string permission, Scope scope, CancellationToken ct)
            => Task.FromResult(new AuthorizationDecision(accountId == AccountId && sessionId == SessionId &&
                permission is "iam.role_assignments.manage" or "TENANT_SUPPORT_READ", "TEST"));
        public Task<EffectivePermissions> EffectiveAsync(Guid accountId, Guid sessionId, Scope scope, CancellationToken ct)
            => throw new NotSupportedException();
    }

    private async Task<Role> RoleAsync(Guid tenant, string name)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var role = new Role { RoleId = Guid.NewGuid(), Code = "ROLE_" + Guid.NewGuid().ToString("N")[..8], Name = name, RoleType = RoleType.CUSTOM,
            OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = tenant, Status = RoleStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
        db.Roles.Add(role);
        await db.SaveChangesAsync();
        return role;
    }
}
