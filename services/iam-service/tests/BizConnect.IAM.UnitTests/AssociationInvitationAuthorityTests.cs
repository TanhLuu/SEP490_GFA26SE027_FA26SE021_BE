using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Invitations;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class AssociationInvitationAuthorityTests
{
    private sealed class UnitRelationship(Guid unit, Guid tenant) : IScopeRelationshipValidator
    {
        public Task<bool> IsUnitWithinTenantAsync(Guid unitId, Guid tenantId, CancellationToken ct)
            => Task.FromResult(unitId == unit && tenantId == tenant);
    }

    [Fact]
    public async Task Staff_invitation_authority_requires_current_association_admin_and_authoritative_tenant_or_unit_scope()
    {
        var actor = Guid.NewGuid(); var tenant = Guid.NewGuid(); var unit = Guid.NewGuid();
        var role = new Role { RoleId = Guid.NewGuid(), Code = "ASSOCIATION_ADMIN", Name = "Association administrator", RoleType = RoleType.SYSTEM,
            OwnerScopeType = OwnerScopeType.PLATFORM, Status = RoleStatus.ACTIVE };
        var assignment = new AccountRoleAssignment { AccountId = actor, RoleId = role.RoleId,
            TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant, Status = RoleAssignmentStatus.ACTIVE,
            EffectiveFrom = DateTimeOffset.UtcNow.AddMinutes(-1) };
        var paths = new List<AuthorizationPath> { new(assignment, role,
            new Permission { Code = "iam.access_invitations.manage", Name = "Manage invitations", ServiceName = "iam-service", Status = PermissionStatus.ACTIVE }, [ScopeType.TENANT, ScopeType.UNIT]) };
        var validator = new InvitationDelegationValidator(new DelegationStore(role, [], paths), new OwnedPermissions(),
            new NoAccountWrites(), new ScopeRules(new UnitRelationship(unit, tenant)), TimeProvider.System);
        await validator.RequireAssociationAdminAsync(actor, new(ScopeType.TENANT, tenant), default);
        await validator.RequireAssociationAdminAsync(actor, new(ScopeType.UNIT, unit), default);
        foreach (var denied in new[] { new Scope(ScopeType.TENANT, Guid.NewGuid()), new Scope(ScopeType.UNIT, Guid.NewGuid()) })
            Assert.Equal("ASSOCIATION_ADMIN_REQUIRED", (await Assert.ThrowsAsync<IamException>(() => validator.RequireAssociationAdminAsync(actor, denied, default))).Code);
        assignment.RevokedAt = DateTimeOffset.UtcNow;
        await Assert.ThrowsAsync<IamException>(() => validator.RequireAssociationAdminAsync(actor, new(ScopeType.TENANT, tenant), default));
        assignment.RevokedAt = null;
        role.Code = "SUPER_ADMIN"; assignment.TargetScopeType = ScopeType.PLATFORM; assignment.TargetScopeId = null;
        await Assert.ThrowsAsync<IamException>(() => validator.RequireAssociationAdminAsync(actor, new(ScopeType.TENANT, tenant), default));
    }
}
