using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authorization.Commands.RevokeRoleAssignment;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Application.Features.Staff.Commands.CreateStaffAccount;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.UnitTests.Common;

/// <summary>Association T1, its administrator (aa@hiephoi.vn) and the custom role CONTENT_EDITOR.</summary>
public sealed class AssociationWorld
{
    public readonly IamHarness H = new();
    public readonly Guid Tenant = Guid.NewGuid();
    public readonly Scope Scope;
    public readonly FakeCurrent Admin;
    public readonly Role Editor;

    public AssociationWorld(bool grantContentPermission = true)
    {
        Scope = new Scope(ScopeType.TENANT, Tenant);
        var admin = H.Accounts.Seed("aa@hiephoi.vn");
        Admin = new FakeCurrent(admin.AccountId, Guid.NewGuid());
        H.Rbac.Assign(admin.AccountId, H.Rbac.SeedSystem("ASSOCIATION_ADMIN"), ScopeType.TENANT, Tenant);
        Editor = H.Rbac.SeedCustom(Tenant, permissions: "COMMUNITY_CONTENT_MANAGE");
        foreach (var p in new[] { "iam.role_assignments.manage", "iam.role_assignments.read", "iam.roles.read", "iam.roles.manage",
                     "iam.role_permissions.manage", "iam.permissions.read", "COMMUNITY_EVENT_MANAGE" })
            H.Authorization.Allow(p, Scope);
        if (grantContentPermission) H.Authorization.Allow("COMMUNITY_CONTENT_MANAGE", Scope);
    }

    public StaffActions Staff => H.StaffActions(Admin);
    public RoleActions Roles(ICurrentAccount? current = null) => H.RoleActions(current ?? Admin);
    public StaffScopeRequest InTenant(Guid? tenant = null) => new() { TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant ?? Tenant };

    public Task<StaffAccountResult> CreateStaff(string email = "staff@hiephoi.vn", Guid? role = null, Guid? tenant = null) =>
        new CreateStaffAccountCommandHandler(H.Rbac, H.Accounts, H.Delegation(), Staff, H.Hasher, H.Policy, H.Clock).Handle(new(new CreateStaffAccountRequest
        {
            Email = email, DisplayName = "Hoàng Thị E", RoleId = role ?? Editor.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant ?? Tenant
        }), default);

    public Task<AssignmentView> RevokeAssignment(Guid assignment, string reason = "Nghỉ việc") =>
        new RevokeRoleAssignmentCommandHandler(H.Rbac, Roles(), H.Scopes, H.Clock).Handle(new(assignment, new RevokeRoleRequest { Reason = reason, Version = 0 }), default);
}
