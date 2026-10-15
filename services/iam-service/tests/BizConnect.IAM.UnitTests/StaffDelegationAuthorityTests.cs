using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class StaffDelegationAuthorityTests
{
    [Fact]
    public async Task Staff_delegation_authority_requires_current_association_admin_in_own_tenant()
    {
        var actor = Guid.NewGuid(); var tenant = Guid.NewGuid();
        var role = new Role { RoleId = Guid.NewGuid(), Code = "ASSOCIATION_ADMIN", Name = "Association administrator", RoleType = RoleType.SYSTEM,
            OwnerScopeType = OwnerScopeType.PLATFORM, Status = RoleStatus.ACTIVE };
        var assignment = new AccountRoleAssignment { AccountId = actor, RoleId = role.RoleId,
            TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant, Status = RoleAssignmentStatus.ACTIVE,
            EffectiveFrom = DateTimeOffset.UtcNow.AddMinutes(-1) };
        var paths = new List<AuthorizationPath> { new(assignment, role,
            new Permission { Code = "iam.role_assignments.manage", Name = "Manage assignments", ServiceName = "iam-service", Status = PermissionStatus.ACTIVE }, [ScopeType.TENANT]) };
        var validator = new StaffDelegationValidator(new DelegationStore(role, [], paths), new OwnedPermissions(),
            new ScopeRules(), TimeProvider.System);
        await validator.RequireAssociationAdminAsync(actor, new(ScopeType.TENANT, tenant), default);
        foreach (var denied in new[] { new Scope(ScopeType.TENANT, Guid.NewGuid()), new Scope(ScopeType.COMPANY, tenant) })
            Assert.Equal("ASSOCIATION_ADMIN_REQUIRED", (await Assert.ThrowsAsync<IamException>(() => validator.RequireAssociationAdminAsync(actor, denied, default))).Code);
        assignment.RevokedAt = DateTimeOffset.UtcNow;
        await Assert.ThrowsAsync<IamException>(() => validator.RequireAssociationAdminAsync(actor, new(ScopeType.TENANT, tenant), default));
        assignment.RevokedAt = null;
        role.Code = "SUPER_ADMIN"; assignment.TargetScopeType = ScopeType.PLATFORM; assignment.TargetScopeId = null;
        await Assert.ThrowsAsync<IamException>(() => validator.RequireAssociationAdminAsync(actor, new(ScopeType.TENANT, tenant), default));
    }
}
