using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class AssociationStaffAssignmentTests
{
    [Fact]
    public async Task Grant_and_revoke_reject_platform_admin_and_foreign_or_revoked_association_authority_before_writes()
    {
        var actor = Guid.NewGuid(); var tenant = Guid.NewGuid();
        var admin = new Role { RoleId = Guid.NewGuid(), Code = "SUPER_ADMIN", Name = "Admin", RoleType = RoleType.SYSTEM,
            OwnerScopeType = OwnerScopeType.PLATFORM, Status = RoleStatus.ACTIVE };
        var authority = new AccountRoleAssignment { AccountId = actor, RoleId = admin.RoleId,
            TargetScopeType = ScopeType.PLATFORM, Status = RoleAssignmentStatus.ACTIVE, EffectiveFrom = DateTimeOffset.UtcNow.AddMinutes(-1) };
        var permission = new Permission { Code = "iam.role_assignments.manage", Name = "Manage", ServiceName = "iam-service", Status = PermissionStatus.ACTIVE };
        var custom = new Role { RoleId = Guid.NewGuid(), Code = "STAFF", Name = "Staff", RoleType = RoleType.CUSTOM,
            OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = tenant, Status = RoleStatus.ACTIVE };
        var assignment = new AccountRoleAssignment { AssignmentId = Guid.NewGuid(), RoleId = custom.RoleId,
            TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant, Status = RoleAssignmentStatus.ACTIVE };
        var accounts = new NoAccountWrites();
        var store = new DelegationStore(custom, [], [new(authority, admin, permission, [ScopeType.PLATFORM, ScopeType.TENANT])], assignment);
        var service = new RoleManagementService(store, accounts,
            new OwnedPermissions("iam.role_assignments.manage", "iam.role_assignments.read", "iam.roles.read"),
            new TestActor(actor, Guid.NewGuid()), new ScopeRules(new NoRelationships()), TimeProvider.System);
        async Task Denied()
        {
            Assert.Equal("ASSOCIATION_ADMIN_REQUIRED", (await Assert.ThrowsAsync<IamException>(() => service.GrantAsync(new()
                { AccountId = Guid.NewGuid(), RoleId = custom.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant }))).Code);
            Assert.Equal("RESOURCE_NOT_FOUND", (await Assert.ThrowsAsync<IamException>(() => service.RevokeAsync(assignment.AssignmentId,
                new() { Version = assignment.Version, Reason = "Denied" }))).Code);
            Assert.Equal(RoleAssignmentStatus.ACTIVE, assignment.Status);
            Assert.Equal(0, accounts.Events);
        }
        await Denied();
        admin.Code = "ASSOCIATION_ADMIN"; authority.TargetScopeType = ScopeType.TENANT; authority.TargetScopeId = Guid.NewGuid();
        await Denied();
        authority.TargetScopeId = tenant; authority.RevokedAt = DateTimeOffset.UtcNow;
        await Denied();
        authority.RevokedAt = null;
        var revoked = await service.RevokeAsync(assignment.AssignmentId, new() { Version = assignment.Version, Reason = "Staff left" });
        Assert.Equal("REVOKED", revoked.Status);
        Assert.Equal(actor, assignment.RevokedByAccountId);
        Assert.Equal(1, accounts.Events);
    }
    private sealed class NoRelationships : IScopeRelationshipValidator
    {
        public Task<bool> IsUnitWithinTenantAsync(Guid unitId, Guid tenantId, CancellationToken ct) => Task.FromResult(false);
    }
}
