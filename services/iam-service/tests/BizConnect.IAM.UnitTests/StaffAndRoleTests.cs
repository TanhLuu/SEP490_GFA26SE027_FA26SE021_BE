using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests;

/// <summary>FN-009 association staff accounts, FN-010 custom roles and permissions.</summary>
public sealed partial class StaffAndRoleTests
{
    private readonly IamHarness _h = new();
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Scope _scope;
    private readonly FakeCurrent _aa;
    private readonly Role _editor;

    public StaffAndRoleTests()
    {
        _scope = new Scope(ScopeType.TENANT, _tenant);
        var admin = _h.Accounts.Seed("aa@hiephoi.vn");
        _aa = new FakeCurrent(admin.AccountId, Guid.NewGuid());
        _h.Rbac.Assign(admin.AccountId, _h.Rbac.SeedSystem("ASSOCIATION_ADMIN"), ScopeType.TENANT, _tenant);
        _editor = _h.Rbac.SeedCustom(_tenant, permissions: "COMMUNITY_CONTENT_MANAGE");
        foreach (var p in new[] { "iam.role_assignments.manage", "iam.role_assignments.read", "iam.roles.read", "iam.roles.manage",
                     "iam.role_permissions.manage", "iam.permissions.read", "COMMUNITY_CONTENT_MANAGE", "COMMUNITY_EVENT_MANAGE" })
            _h.Authorization.Allow(p, _scope);
    }

    private CreateStaffAccountRequest Staff(string email = "staff@hiephoi.vn", Guid? role = null, Guid? tenant = null) => new()
    {
        Email = email, DisplayName = "Hoang Thi E", RoleId = role ?? _editor.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant ?? _tenant
    };

    // FN-009-01 Create and view staff accounts
    [Fact, UnitCase("FN-009-01", "UTCID01", "N", Pre = "AA of tenant T1; CUSTOM role CONTENT_EDITOR active", Input = "email=staff@hiephoi.vn; role=CONTENT_EDITOR; scope=TENANT T1",
        Return = "ACTIVE account, MustChangePassword=true, assignment ACTIVE, temporary password emailed", Log = "StaffAccountCreated")]
    public async Task FN009_01_UTCID01_CreateStaff_Valid()
    {
        var result = await _h.Staff(_aa).CreateAsync(Staff());
        Assert.True(result.EmailSent);
        Assert.True(_h.Accounts.Credentials[result.AccountId].MustChangePassword);
        Assert.NotNull(_h.StaffSender.LastPassword);
        Assert.Contains("StaffAccountCreated", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-009-01", "UTCID02", "A", Pre = "Email already belongs to an account", Input = "email=aa@hiephoi.vn",
        Return = "No account, no assignment", Exception = "IamException EMAIL_ALREADY_REGISTERED")]
    public async Task FN009_01_UTCID02_CreateStaff_ExistingEmail_Conflict()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Staff(_aa).CreateAsync(Staff("aa@hiephoi.vn")));
        Assert.Equal("EMAIL_ALREADY_REGISTERED", ex.Code);
    }

    [Fact, UnitCase("FN-009-01", "UTCID03", "A", Pre = "Actor is AA of T1 only", Input = "scope=TENANT T2 (another association)",
        Return = "No account", Exception = "IamException ASSOCIATION_ADMIN_REQUIRED")]
    public async Task FN009_01_UTCID03_CreateStaff_OtherTenant_Forbidden()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Staff(_aa).CreateAsync(Staff(tenant: Guid.NewGuid())));
        Assert.Equal("ASSOCIATION_ADMIN_REQUIRED", ex.Code);
    }

    [Fact, UnitCase("FN-009-01", "UTCID04", "A", Pre = "Role CONTENT_EDITOR INACTIVE", Input = "role=CONTENT_EDITOR",
        Return = "No account", Exception = "IamException STAFF_ROLE_INVALID")]
    public async Task FN009_01_UTCID04_CreateStaff_InactiveRole_Rejected()
    {
        var inactive = _h.Rbac.SeedCustom(_tenant, "OLD_ROLE", RoleStatus.INACTIVE);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Staff(_aa).CreateAsync(Staff(role: inactive.RoleId)));
        Assert.Equal("STAFF_ROLE_INVALID", ex.Code);
    }

    [Fact, UnitCase("FN-009-01", "UTCID05", "N", Pre = "Staff member created in T1", Input = "detail of that staff account",
        Return = "AwaitingFirstPassword=true; 1 assignment; permissions of CONTENT_EDITOR")]
    public async Task FN009_01_UTCID05_StaffDetail_ShowsAssignmentAndPermissions()
    {
        var service = _h.Staff(_aa);
        var created = await service.CreateAsync(Staff());
        var detail = await service.DetailAsync(created.AccountId, new StaffScopeRequest { TargetScopeType = ScopeType.TENANT, TargetScopeId = _tenant });
        Assert.True(detail.AwaitingFirstPassword);
        Assert.Single(detail.Assignments);
        Assert.Equal("COMMUNITY_CONTENT_MANAGE", Assert.Single(detail.Permissions).Code);
    }

    // FN-009-02 Manage staff access and reinstatement
    [Fact, UnitCase("FN-009-02", "UTCID01", "N", Pre = "Staff assignment ACTIVE (version 0)", Input = "revoke assignment; reason=Nghi viec; version=0",
        Return = "Assignment REVOKED", Log = "RoleAssignmentRevoked")]
    public async Task FN009_02_UTCID01_RevokeStaffAssignment()
    {
        var created = await _h.Staff(_aa).CreateAsync(Staff());
        var view = await _h.Roles(_aa).RevokeAsync(created.AssignmentId, new RevokeRoleRequest { Reason = "Nghi viec", Version = 0 });
        Assert.Equal("REVOKED", view.Status);
        Assert.Contains("RoleAssignmentRevoked", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-009-02", "UTCID02", "N", Pre = "Former staff of T1 with REVOKED assignment", Input = "reinstate with role CONTENT_EDITOR",
        Return = "New ACTIVE assignment", Log = "RoleAssignmentGranted")]
    public async Task FN009_02_UTCID02_ReinstateFormerStaff()
    {
        var former = _h.Accounts.Seed("former@hiephoi.vn");
        _h.Rbac.Assign(former.AccountId, _editor, ScopeType.TENANT, _tenant, RoleAssignmentStatus.REVOKED);
        var view = await _h.Staff(_aa).ReinstateAsync(former.AccountId,
            new ReinstateStaffRequest { RoleId = _editor.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = _tenant });
        Assert.Equal("ACTIVE", view.Status);
    }

    [Fact, UnitCase("FN-009-02", "UTCID03", "A", Pre = "Account never worked for T1", Input = "reinstate unrelated account",
        Return = "No assignment", Exception = "IamException STAFF_ACCOUNT_NOT_FOUND")]
    public async Task FN009_02_UTCID03_ReinstateUnrelatedAccount_NotFound()
    {
        var outsider = _h.Accounts.Seed("outsider@abc.vn");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Staff(_aa).ReinstateAsync(outsider.AccountId,
            new ReinstateStaffRequest { RoleId = _editor.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = _tenant }));
        Assert.Equal("STAFF_ACCOUNT_NOT_FOUND", ex.Code);
    }

    [Fact, UnitCase("FN-009-02", "UTCID04", "A", Pre = "Staff still has an ACTIVE assignment", Input = "reinstate again",
        Return = "No duplicate assignment", Exception = "IamException ROLE_ALREADY_ASSIGNED")]
    public async Task FN009_02_UTCID04_ReinstateActiveStaff_Conflict()
    {
        var created = await _h.Staff(_aa).CreateAsync(Staff());
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Staff(_aa).ReinstateAsync(created.AccountId,
            new ReinstateStaffRequest { RoleId = _editor.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = _tenant }));
        Assert.Equal("ROLE_ALREADY_ASSIGNED", ex.Code);
    }

    [Fact, UnitCase("FN-009-02", "UTCID05", "B", Pre = "Staff list of T1 has 2 people", Input = "page=1; size=1",
        Return = "1 item; Total=2")]
    public async Task FN009_02_UTCID05_ListStaff_Paged()
    {
        var service = _h.Staff(_aa);
        await service.CreateAsync(Staff());
        await service.CreateAsync(Staff("staff2@hiephoi.vn"));
        var page = await service.ListAsync(new StaffScopeRequest { TargetScopeType = ScopeType.TENANT, TargetScopeId = _tenant }, null, 1, 1);
        Assert.Single(page.Items);
        Assert.True(page.Total >= 2);
    }

    // FN-009-03 Reissue temporary password
    [Fact, UnitCase("FN-009-03", "UTCID01", "N", Pre = "Staff never signed in (MustChangePassword=true)", Input = "reissue for staff in T1",
        Return = "New temporary password emailed; credential version +1", Log = "StaffTemporaryPasswordReissued")]
    public async Task FN009_03_UTCID01_Reissue_NotActivated()
    {
        var service = _h.Staff(_aa);
        var created = await service.CreateAsync(Staff());
        var first = _h.StaffSender.LastPassword;
        var result = await service.ReissueTemporaryPasswordAsync(created.AccountId, new StaffScopeRequest { TargetScopeType = ScopeType.TENANT, TargetScopeId = _tenant });
        Assert.True(result.EmailSent);
        Assert.NotEqual(first, _h.StaffSender.LastPassword);
        Assert.Equal(2, _h.Accounts.Credentials[created.AccountId].CredentialVersion);
    }

    [Fact, UnitCase("FN-009-03", "UTCID02", "A", Pre = "Staff already set their own password", Input = "reissue",
        Return = "Password unchanged", Exception = "IamException STAFF_ALREADY_ACTIVATED")]
    public async Task FN009_03_UTCID02_Reissue_AlreadyActivated_Conflict()
    {
        var service = _h.Staff(_aa);
        var created = await service.CreateAsync(Staff());
        _h.Accounts.Credentials[created.AccountId].MustChangePassword = false;
        var ex = await Assert.ThrowsAsync<IamException>(() => service.ReissueTemporaryPasswordAsync(created.AccountId,
            new StaffScopeRequest { TargetScopeType = ScopeType.TENANT, TargetScopeId = _tenant }));
        Assert.Equal("STAFF_ALREADY_ACTIVATED", ex.Code);
    }

    [Fact, UnitCase("FN-009-03", "UTCID03", "A", Pre = "Staff belongs to T1", Input = "reissue with scope TENANT T2",
        Return = "Password unchanged", Exception = "IamException STAFF_ACCOUNT_NOT_FOUND")]
    public async Task FN009_03_UTCID03_Reissue_WrongScope_NotFound()
    {
        var service = _h.Staff(_aa);
        var created = await service.CreateAsync(Staff());
        var ex = await Assert.ThrowsAsync<IamException>(() => service.ReissueTemporaryPasswordAsync(created.AccountId,
            new StaffScopeRequest { TargetScopeType = ScopeType.TENANT, TargetScopeId = Guid.NewGuid() }));
        Assert.Equal("STAFF_ACCOUNT_NOT_FOUND", ex.Code);
    }

    [Fact, UnitCase("FN-009-03", "UTCID04", "N", Pre = "Mail provider rejects the message", Input = "reissue",
        Return = "EmailSent=false; credential still replaced (can retry)")]
    public async Task FN009_03_UTCID04_Reissue_EmailRejected_ReportsNotSent()
    {
        var service = _h.Staff(_aa);
        var created = await service.CreateAsync(Staff());
        _h.StaffSender.Accept = false;
        var result = await service.ReissueTemporaryPasswordAsync(created.AccountId, new StaffScopeRequest { TargetScopeType = ScopeType.TENANT, TargetScopeId = _tenant });
        Assert.False(result.EmailSent);
    }

    // FN-010-01 Create and update custom roles
    [Fact, UnitCase("FN-010-01", "UTCID01", "N", Pre = "AA holds iam.roles.manage on T1", Input = "name='Thu ky su kien'; code empty; owner=TENANT T1",
        Return = "CUSTOM role ACTIVE with generated code THU_KY_SU_KIEN", Log = "CustomRoleCreated")]
    public async Task FN010_01_UTCID01_CreateRole_GeneratesCode()
    {
        var role = await _h.Roles(_aa).CreateAsync(new CreateRoleRequest { Name = "Thư ký sự kiện", OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = _tenant });
        Assert.Equal("THU_KY_SU_KIEN", role.Code);
        Assert.Equal("CUSTOM", role.RoleType);
        Assert.Contains("CustomRoleCreated", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-010-01", "UTCID02", "A", Pre = "Role code CONTENT_EDITOR exists in T1", Input = "code=CONTENT_EDITOR",
        Return = "No role", Exception = "IamException ROLE_CODE_ALREADY_EXISTS")]
    public async Task FN010_01_UTCID02_CreateRole_DuplicateCode_Conflict()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Roles(_aa).CreateAsync(
            new CreateRoleRequest { Code = "CONTENT_EDITOR", Name = "Bien tap", OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = _tenant }));
        Assert.Equal("ROLE_CODE_ALREADY_EXISTS", ex.Code);
    }

    [Fact, UnitCase("FN-010-01", "UTCID03", "A", Pre = "AA of T1", Input = "code=SUPER_ADMIN (reserved)",
        Return = "No role", Exception = "IamException RESERVED_ROLE_CODE")]
    public async Task FN010_01_UTCID03_CreateRole_ReservedCode_Rejected()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Roles(_aa).CreateAsync(
            new CreateRoleRequest { Code = "SUPER_ADMIN", Name = "x", OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = _tenant }));
        Assert.Equal("RESERVED_ROLE_CODE", ex.Code);
    }

    [Fact, UnitCase("FN-010-01", "UTCID04", "B", Pre = "Role CONTENT_EDITOR version 0", Input = "rename to name of 151 characters (max 150); version=0",
        Return = "Name unchanged", Exception = "IamException INVALID_ROLE_NAME")]
    public async Task FN010_01_UTCID04_UpdateRole_NameTooLong_Rejected()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Roles(_aa).UpdateAsync(_editor.RoleId, new UpdateRoleRequest { Name = new string('n', 151), Version = 0 }));
        Assert.Equal("INVALID_ROLE_NAME", ex.Code);
    }

    [Fact, UnitCase("FN-010-01", "UTCID05", "N", Pre = "Role CONTENT_EDITOR version 0", Input = "name='Bien tap vien'; version=0",
        Return = "Renamed; version 1", Log = "CustomRoleUpdated")]
    public async Task FN010_01_UTCID05_UpdateRole_Renames()
    {
        var view = await _h.Roles(_aa).UpdateAsync(_editor.RoleId, new UpdateRoleRequest { Name = "Bien tap vien", Version = 0 });
        Assert.Equal("Bien tap vien", view.Name);
        Assert.Equal(1, view.Version);
    }

    // FN-010-02 Configure permissions and assign/revoke roles
    [Fact, UnitCase("FN-010-02", "UTCID01", "N", Pre = "AA holds both permissions on T1", Input = "permissions=[COMMUNITY_CONTENT_MANAGE, COMMUNITY_EVENT_MANAGE]; version=0",
        Return = "Role permissions replaced", Log = "RolePermissionsChanged")]
    public async Task FN010_02_UTCID01_ReplacePermissions_Valid()
    {
        await _h.Roles(_aa).ReplacePermissionsAsync(_editor.RoleId,
            new RolePermissionsRequest { PermissionCodes = ["COMMUNITY_CONTENT_MANAGE", "COMMUNITY_EVENT_MANAGE"], Version = 0 });
        Assert.Equal(2, _h.Rbac.RolePermissionCodes[_editor.RoleId].Count);
        Assert.Contains("RolePermissionsChanged", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-010-02", "UTCID02", "A", Pre = "AA of T1", Input = "permissions=[iam.accounts.manage] (platform-only, not delegable)",
        Return = "Permissions unchanged", Exception = "IamException PERMISSION_NOT_ASSIGNABLE")]
    public async Task FN010_02_UTCID02_ReplacePermissions_PlatformPermission_Rejected()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Roles(_aa).ReplacePermissionsAsync(_editor.RoleId,
            new RolePermissionsRequest { PermissionCodes = ["iam.accounts.manage"], Version = 0 }));
        Assert.Equal("PERMISSION_NOT_ASSIGNABLE", ex.Code);
    }

    [Fact, UnitCase("FN-010-02", "UTCID03", "A", Pre = "AA of T1", Input = "permissions=[COMMUNITY_CONTENT_MANAGE, COMMUNITY_CONTENT_MANAGE]",
        Return = "Permissions unchanged", Exception = "IamException DUPLICATE_PERMISSION_CODE")]
    public async Task FN010_02_UTCID03_ReplacePermissions_Duplicate_Rejected()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Roles(_aa).ReplacePermissionsAsync(_editor.RoleId,
            new RolePermissionsRequest { PermissionCodes = ["COMMUNITY_CONTENT_MANAGE", "COMMUNITY_CONTENT_MANAGE"], Version = 0 }));
        Assert.Equal("DUPLICATE_PERMISSION_CODE", ex.Code);
    }

    [Fact, UnitCase("FN-010-02", "UTCID04", "A", Pre = "AA lacks COMMUNITY_SURVEY_MANAGE itself", Input = "permissions=[COMMUNITY_SURVEY_MANAGE]",
        Return = "Permissions unchanged (cannot delegate more than own authority)", Exception = "IamException FORBIDDEN")]
    public async Task FN010_02_UTCID04_ReplacePermissions_BeyondOwnAuthority_Forbidden()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Roles(_aa).ReplacePermissionsAsync(_editor.RoleId,
            new RolePermissionsRequest { PermissionCodes = ["COMMUNITY_SURVEY_MANAGE"], Version = 0 }));
        Assert.Equal("FORBIDDEN", ex.Code);
    }

    [Fact, UnitCase("FN-010-02", "UTCID05", "B", Pre = "AA of T1", Input = "101 permission codes (max 100)",
        Return = "Permissions unchanged", Exception = "IamException INVALID_PERMISSIONS")]
    public async Task FN010_02_UTCID05_ReplacePermissions_TooMany_Rejected()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Roles(_aa).ReplacePermissionsAsync(_editor.RoleId,
            new RolePermissionsRequest { PermissionCodes = Enumerable.Range(0, 101).Select(i => $"P{i}").ToList(), Version = 0 }));
        Assert.Equal("INVALID_PERMISSIONS", ex.Code);
    }

    // FN-010-03 Activate or deactivate a role
    [Fact, UnitCase("FN-010-03", "UTCID01", "N", Pre = "Role CONTENT_EDITOR ACTIVE, version 0", Input = "deactivate; version=0",
        Return = "Status INACTIVE; version 1", Log = "CustomRoleDeactivated")]
    public async Task FN010_03_UTCID01_Deactivate()
    {
        var view = await _h.Roles(_aa).SetActiveAsync(_editor.RoleId, new VersionRequest { Version = 0 }, false);
        Assert.Equal("INACTIVE", view.Status);
        Assert.Contains("CustomRoleDeactivated", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-010-03", "UTCID02", "N", Pre = "Role INACTIVE; AA still holds every permission of the role", Input = "activate; version=0",
        Return = "Status ACTIVE", Log = "CustomRoleActivated")]
    public async Task FN010_03_UTCID02_Reactivate()
    {
        _editor.Status = RoleStatus.INACTIVE;
        var view = await _h.Roles(_aa).SetActiveAsync(_editor.RoleId, new VersionRequest { Version = 0 }, true);
        Assert.Equal("ACTIVE", view.Status);
    }

    [Fact, UnitCase("FN-010-03", "UTCID03", "A", Pre = "SYSTEM role ASSOCIATION_ADMIN", Input = "deactivate SYSTEM role",
        Return = "Status unchanged", Exception = "IamException SYSTEM_ROLE_IMMUTABLE")]
    public async Task FN010_03_UTCID03_DeactivateSystemRole_Rejected()
    {
        _h.Authorization.AllowAll = true;
        var system = _h.Rbac.Roles.Values.Single(r => r.Code == "ASSOCIATION_ADMIN");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Roles(_aa).SetActiveAsync(system.RoleId, new VersionRequest { Version = 0 }, false));
        Assert.Equal("SYSTEM_ROLE_IMMUTABLE", ex.Code);
    }

    [Fact, UnitCase("FN-010-03", "UTCID04", "B", Pre = "Role version 0", Input = "version=null",
        Return = "Status unchanged", Exception = "IamException VERSION_REQUIRED")]
    public async Task FN010_03_UTCID04_MissingVersion_Rejected()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Roles(_aa).SetActiveAsync(_editor.RoleId, new VersionRequest(), false));
        Assert.Equal("VERSION_REQUIRED", ex.Code);
    }

    // FN-010-04 View system roles and preset permissions (SA)
    private FakeCurrent SuperAdmin()
    {
        var sa = _h.Accounts.Seed("sa@bizconnect.test");
        var platform = new Scope(ScopeType.PLATFORM, null);
        _h.Authorization.Allow("iam.roles.read", platform).Allow("iam.permissions.read", platform);
        return new FakeCurrent(sa.AccountId, Guid.NewGuid());
    }

    [Fact, UnitCase("FN-010-04", "UTCID01", "N", Pre = "SA holds iam.roles.read on PLATFORM", Input = "list roles owner=PLATFORM",
        Return = "SYSTEM role ASSOCIATION_ADMIN listed")]
    public async Task FN010_04_UTCID01_ListSystemRoles()
    {
        var page = await _h.Roles(SuperAdmin()).ListAsync(OwnerScopeType.PLATFORM, null);
        Assert.Contains(page.Items, r => r.Code == "ASSOCIATION_ADMIN" && r.RoleType == "SYSTEM");
    }

    [Fact, UnitCase("FN-010-04", "UTCID02", "N", Pre = "SA holds iam.permissions.read on PLATFORM", Input = "permission catalog for PLATFORM",
        Return = "Full catalog including platform-only permissions")]
    public async Task FN010_04_UTCID02_PlatformCatalog_IsComplete()
    {
        var permissions = await _h.Roles(SuperAdmin()).PermissionsAsync(new Scope(ScopeType.PLATFORM, null));
        Assert.Equal(IamAuthorizationCatalog.Permissions.Count, permissions.Count);
        Assert.Contains(permissions, p => p.Code == "iam.accounts.manage");
    }

    [Fact, UnitCase("FN-010-04", "UTCID03", "N", Pre = "AA holds iam.permissions.read on T1", Input = "permission catalog for TENANT T1",
        Return = "Only delegable TENANT permissions; no iam.roles.manage, no platform permissions")]
    public async Task FN010_04_UTCID03_TenantCatalog_OnlyDelegable()
    {
        var permissions = await _h.Roles(_aa).PermissionsAsync(_scope);
        Assert.DoesNotContain(permissions, p => p.Code is "iam.roles.manage" or "iam.accounts.manage");
        Assert.Contains(permissions, p => p.Code == "COMMUNITY_CONTENT_MANAGE");
    }

    [Fact, UnitCase("FN-010-04", "UTCID04", "A", Pre = "Business owner without iam.roles.read", Input = "list roles owner=PLATFORM",
        Return = "No data", Exception = "IamException FORBIDDEN")]
    public async Task FN010_04_UTCID04_ListWithoutPermission_Forbidden()
    {
        var owner = _h.Accounts.Seed("owner@abc.vn");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Roles(new FakeCurrent(owner.AccountId, Guid.NewGuid())).ListAsync(OwnerScopeType.PLATFORM, null));
        Assert.Equal("FORBIDDEN", ex.Code);
    }
}
