using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authorization.Commands.CreateRole;
using BizConnect.IAM.Application.Features.Authorization.Commands.ReplaceRolePermissions;
using BizConnect.IAM.Application.Features.Authorization.Commands.SetRoleActive;
using BizConnect.IAM.Application.Features.Authorization.Commands.UpdateRole;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetEffectivePermissions;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetRole;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetRolePermissions;
using BizConnect.IAM.Application.Features.Authorization.Queries.ListPermissions;
using BizConnect.IAM.Application.Features.Authorization.Queries.ListRoles;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization;

public sealed class RoleTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;
    private Guid Editor => _w.Editor.RoleId;

    private Task<RoleView> Create(string name, string? code = null) =>
        new CreateRoleCommandHandler(H.Rbac, _w.Roles(), H.Clock).Handle(new(new CreateRoleRequest { Code = code, Name = name, OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = _w.Tenant }), default);

    private Task<RoleView> Rename(string name) => new UpdateRoleCommandHandler(H.Rbac, _w.Roles(), H.Clock).Handle(new(Editor, new UpdateRoleRequest { Name = name, Version = 0 }), default);

    private Task<RoleView> Permissions(params string[] codes) =>
        new ReplaceRolePermissionsCommandHandler(H.Rbac, _w.Roles(), H.Clock).Handle(new(Editor, new RolePermissionsRequest { PermissionCodes = codes.ToList(), Version = 0 }), default);

    private Task<RoleView> SetActive(Guid role, bool active, long? version = 0) =>
        new SetRoleActiveCommandHandler(H.Rbac, _w.Roles(), H.Clock).Handle(new(role, new VersionRequest { Version = version }, active), default);

    private FakeCurrent SuperAdmin()
    {
        var platform = new Scope(ScopeType.PLATFORM, null);
        H.Authorization.Allow("iam.roles.read", platform).Allow("iam.permissions.read", platform);
        return new FakeCurrent(H.Accounts.Seed("sa@bizconnect.test").AccountId, Guid.NewGuid());
    }

    // FN-010-01 Create and update custom roles
    [Fact, UnitCase("FN-010-01", "UTCID01", "N", Pre = "AA may manage roles in T1", Input = "name 'Thư ký sự kiện', no code", Return = "CUSTOM role with code THU_KY_SU_KIEN",
        Log = "CustomRoleCreated")]
    public async Task FN010_01_UTCID01_CreatesRoleWithGeneratedCode()
    {
        var role = await Create("Thư ký sự kiện");

        Assert.Equal("THU_KY_SU_KIEN", role.Code);
        Assert.Equal("CUSTOM", role.RoleType);
    }

    [Fact, UnitCase("FN-010-01", "UTCID02", "A", Pre = "Code CONTENT_EDITOR exists in T1", Input = "code CONTENT_EDITOR", Return = "No role", Exception = "IamException ROLE_CODE_ALREADY_EXISTS")]
    public Task FN010_01_UTCID02_CodeIsUnique() => Expect.Failure(() => Create("Biên tập", "CONTENT_EDITOR"), "ROLE_CODE_ALREADY_EXISTS");

    [Fact, UnitCase("FN-010-01", "UTCID03", "A", Pre = "AA of T1", Input = "code SUPER_ADMIN (reserved)", Return = "No role", Exception = "IamException RESERVED_ROLE_CODE")]
    public Task FN010_01_UTCID03_SystemCodesAreReserved() => Expect.Failure(() => Create("x", "SUPER_ADMIN"), "RESERVED_ROLE_CODE");

    [Fact, UnitCase("FN-010-01", "UTCID04", "N", Pre = "Role CONTENT_EDITOR version 0", Input = "rename to 'Biên tập viên'", Return = "Renamed; version 1", Log = "CustomRoleUpdated")]
    public async Task FN010_01_UTCID04_RenamesRole()
    {
        var view = await Rename("Biên tập viên");

        Assert.Equal("Biên tập viên", view.Name);
        Assert.Equal(1, view.Version);
    }

    [Fact, UnitCase("FN-010-01", "UTCID05", "B", Pre = "Role CONTENT_EDITOR", Input = "name of 151 characters (max 150)", Return = "Unchanged", Exception = "IamException INVALID_ROLE_NAME")]
    public Task FN010_01_UTCID05_NameOver150IsRejected() => Expect.Failure(() => Rename(new string('n', 151)), "INVALID_ROLE_NAME");

    // FN-010-02 Configure permissions and assign/revoke roles
    [Fact, UnitCase("FN-010-02", "UTCID01", "N", Pre = "AA holds both permissions in T1", Input = "COMMUNITY_CONTENT_MANAGE, COMMUNITY_EVENT_MANAGE", Return = "Role has both permissions",
        Log = "RolePermissionsChanged")]
    public async Task FN010_02_UTCID01_SetsPermissions()
    {
        await Permissions("COMMUNITY_CONTENT_MANAGE", "COMMUNITY_EVENT_MANAGE");

        Assert.Equal(2, H.Rbac.RolePermissionCodes[Editor].Count);
    }

    [Fact, UnitCase("FN-010-02", "UTCID02", "A", Pre = "AA of T1", Input = "iam.accounts.manage (platform only)", Return = "Unchanged", Exception = "IamException PERMISSION_NOT_ASSIGNABLE")]
    public Task FN010_02_UTCID02_PlatformPermissionCannotBeDelegated() => Expect.Failure(() => Permissions("iam.accounts.manage"), "PERMISSION_NOT_ASSIGNABLE");

    [Fact, UnitCase("FN-010-02", "UTCID07", "A", Pre = "AA manages a custom tenant role", Input = "Assign TENANT_FEATURE_CONFIGURE", Return = "Role grants unchanged", Exception = "IamException PERMISSION_NOT_ASSIGNABLE")]
    public async Task FN010_02_UTCID07_CannotDelegateAssociationFeatureControl()
    {
        var before = H.Rbac.RolePermissionCodes[Editor].ToArray();
        await Expect.Failure(() => Permissions("TENANT_FEATURE_CONFIGURE"), "PERMISSION_NOT_ASSIGNABLE");
        Assert.Equal(before, H.Rbac.RolePermissionCodes[Editor].ToArray());
    }

    [Fact, UnitCase("FN-010-02", "UTCID03", "A", Pre = "AA lacks COMMUNITY_SURVEY_MANAGE", Input = "COMMUNITY_SURVEY_MANAGE", Return = "Unchanged (cannot give more than own rights)",
        Exception = "IamException FORBIDDEN")]
    public Task FN010_02_UTCID03_CannotGiveMoreThanOwnRights() => Expect.Failure(() => Permissions("COMMUNITY_SURVEY_MANAGE"), "FORBIDDEN");

    [Fact, UnitCase("FN-010-02", "UTCID04", "B", Pre = "AA of T1", Input = "101 permission codes (max 100)", Return = "Unchanged", Exception = "IamException INVALID_PERMISSIONS")]
    public Task FN010_02_UTCID04_AtMost100Permissions() => Expect.Failure(() => Permissions(Enumerable.Range(0, 101).Select(i => $"P{i}").ToArray()), "INVALID_PERMISSIONS");

    // FN-010-03 Activate or deactivate a role
    [Fact, UnitCase("FN-010-03", "UTCID01", "N", Pre = "Role CONTENT_EDITOR ACTIVE", Input = "deactivate", Return = "INACTIVE", Log = "CustomRoleDeactivated")]
    public async Task FN010_03_UTCID01_Deactivates() => Assert.Equal("INACTIVE", (await SetActive(Editor, false)).Status);

    [Fact, UnitCase("FN-010-03", "UTCID02", "N", Pre = "Role INACTIVE; AA still holds all its permissions", Input = "activate", Return = "ACTIVE", Log = "CustomRoleActivated")]
    public async Task FN010_03_UTCID02_Reactivates()
    {
        _w.Editor.Status = RoleStatus.INACTIVE;

        Assert.Equal("ACTIVE", (await SetActive(Editor, true)).Status);
    }

    [Fact, UnitCase("FN-010-03", "UTCID03", "A", Pre = "SYSTEM role ASSOCIATION_ADMIN", Input = "deactivate it", Return = "Unchanged", Exception = "IamException SYSTEM_ROLE_IMMUTABLE")]
    public Task FN010_03_UTCID03_SystemRolesAreFixed()
    {
        H.Authorization.AllowAll = true;
        return Expect.Failure(() => SetActive(H.Rbac.Roles.Values.Single(r => r.Code == "ASSOCIATION_ADMIN").RoleId, false), "SYSTEM_ROLE_IMMUTABLE");
    }

    [Fact, UnitCase("FN-010-03", "UTCID04", "B", Pre = "Role version 0", Input = "no version", Return = "Unchanged", Exception = "IamException VERSION_REQUIRED")]
    public Task FN010_03_UTCID04_VersionIsRequired() => Expect.Failure(() => SetActive(Editor, false, null), "VERSION_REQUIRED");

    // FN-010-04 View system roles and preset permissions (SA)
    [Fact, UnitCase("FN-010-04", "UTCID01", "N", Pre = "SA may read roles", Input = "platform roles", Return = "SYSTEM role ASSOCIATION_ADMIN listed")]
    public async Task FN010_04_UTCID01_ListsSystemRoles()
    {
        var page = await new ListRolesQueryHandler(H.Rbac, _w.Roles(SuperAdmin())).Handle(new(OwnerScopeType.PLATFORM, null, 1, 20), default);

        Assert.Contains(page.Items, r => r.Code == "ASSOCIATION_ADMIN" && r.RoleType == "SYSTEM");
    }

    [Fact, UnitCase("FN-010-04", "UTCID02", "N", Pre = "AA may read permissions in T1", Input = "permission catalog for T1", Return = "Only delegable association permissions")]
    public async Task FN010_04_UTCID02_AssociationSeesDelegableOnly()
    {
        var permissions = await new ListPermissionsQueryHandler(H.Rbac, _w.Roles()).Handle(new(ScopeType.TENANT, _w.Tenant), default);

        Assert.DoesNotContain(permissions, p => p.Code is "iam.roles.manage" or "iam.accounts.manage");
        Assert.DoesNotContain(permissions, p => p.Code == "TENANT_FEATURE_CONFIGURE");
        Assert.Contains(permissions, p => p.Code == "COMMUNITY_CONTENT_MANAGE");
    }

    [Fact, UnitCase("FN-010-04", "UTCID03", "A", Pre = "Business owner without role-read permission", Input = "platform roles", Return = "No data", Exception = "IamException FORBIDDEN")]
    public Task FN010_04_UTCID03_NeedsReadPermission() => Expect.Failure(
        () => new ListRolesQueryHandler(H.Rbac, _w.Roles(new FakeCurrent(H.Accounts.Seed("owner@abc.vn").AccountId, Guid.NewGuid())))
            .Handle(new(OwnerScopeType.PLATFORM, null, 1, 20), default),
        "FORBIDDEN");

    [Fact, UnitCase("FN-010-02", "UTCID05", "N", Pre = "Role CONTENT_EDITOR has 2 permissions set", Input = "view the role's permissions", Return = "The 2 permissions")]
    public async Task FN010_02_UTCID05_ShowsRolePermissions()
    {
        await Permissions("COMMUNITY_CONTENT_MANAGE", "COMMUNITY_EVENT_MANAGE");

        var permissions = await new GetRolePermissionsQueryHandler(H.Rbac, _w.Roles()).Handle(new(Editor), default);

        Assert.Equal(2, permissions.Count);
    }

    [Fact, UnitCase("FN-010-02", "UTCID06", "N", Pre = "AA holds content permissions in T1", Input = "my effective permissions in T1", Return = "Includes COMMUNITY_CONTENT_MANAGE")]
    public async Task FN010_02_UTCID06_ShowsOwnEffectivePermissions()
    {
        var effective = await new GetEffectivePermissionsQueryHandler(H.Authorization, _w.Admin, _w.Roles()).Handle(new(ScopeType.TENANT, _w.Tenant), default);

        Assert.Contains("COMMUNITY_CONTENT_MANAGE", effective.Permissions);
    }

    [Fact, UnitCase("FN-010-04", "UTCID04", "N", Pre = "Role CONTENT_EDITOR exists in T1", Input = "open the role", Return = "Role CONTENT_EDITOR, CUSTOM")]
    public async Task FN010_04_UTCID04_OpensRole()
    {
        var role = await new GetRoleQueryHandler(_w.Roles()).Handle(new(Editor), default);

        Assert.Equal("CONTENT_EDITOR", role.Code);
        Assert.Equal("CUSTOM", role.RoleType);
    }
}
