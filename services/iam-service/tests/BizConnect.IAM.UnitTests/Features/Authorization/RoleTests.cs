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

    [Fact, UnitCase("FN-010-01", "UTCID04", "B", Pre = "Role CONTENT_EDITOR", Input = "name of 151 characters (max 150)", Return = "Unchanged", Exception = "IamException INVALID_ROLE_NAME")]
    public Task FN010_01_UTCID04_NameOver150IsRejected() => Expect.Failure(() => Rename(new string('n', 151)), "INVALID_ROLE_NAME");

    [Fact, UnitCase("FN-010-02", "UTCID03", "A", Pre = "AA of T1", Input = "iam.accounts.manage (platform only)", Return = "Unchanged", Exception = "IamException PERMISSION_NOT_ASSIGNABLE")]
    public Task FN010_02_UTCID03_PlatformPermissionCannotBeDelegated() => Expect.Failure(() => Permissions("iam.accounts.manage"), "PERMISSION_NOT_ASSIGNABLE");

    [Fact, UnitCase("FN-010-02", "UTCID04", "B", Pre = "AA of T1", Input = "101 permission codes (max 100)", Return = "Unchanged", Exception = "IamException INVALID_PERMISSIONS")]
    public Task FN010_02_UTCID04_AtMost100Permissions() => Expect.Failure(() => Permissions(Enumerable.Range(0, 101).Select(i => $"P{i}").ToArray()), "INVALID_PERMISSIONS");

    // FN-010-03 Activate or deactivate a role
    [Fact, UnitCase("FN-010-03", "UTCID01", "N", Pre = "Role CONTENT_EDITOR ACTIVE", Input = "deactivate", Return = "INACTIVE", Log = "CustomRoleDeactivated")]
    public async Task FN010_03_UTCID01_Deactivates() => Assert.Equal("INACTIVE", (await SetActive(Editor, false)).Status);

    [Fact, UnitCase("FN-010-04", "UTCID02", "A", Pre = "Business owner without role-read permission", Input = "platform roles", Return = "No data", Exception = "IamException FORBIDDEN")]
    public Task FN010_04_UTCID02_NeedsReadPermission() => Expect.Failure(
        () => new ListRolesQueryHandler(H.Rbac, _w.Roles(new FakeCurrent(H.Accounts.Seed("owner@abc.vn").AccountId, Guid.NewGuid())))
            .Handle(new(OwnerScopeType.PLATFORM, null, 1, 20), default),
        "FORBIDDEN");

    [Fact, UnitCase("FN-010-02", "UTCID01", "N", Pre = "Role CONTENT_EDITOR has 2 permissions set", Input = "view the role's permissions", Return = "The 2 permissions")]
    public async Task FN010_02_UTCID01_ShowsRolePermissions()
    {
        await Permissions("COMMUNITY_CONTENT_MANAGE", "COMMUNITY_EVENT_MANAGE");

        var permissions = await new GetRolePermissionsQueryHandler(H.Rbac, _w.Roles()).Handle(new(Editor), default);

        Assert.Equal(2, permissions.Count);
    }

    [Fact, UnitCase("FN-010-02", "UTCID02", "N", Pre = "AA holds content permissions in T1", Input = "my effective permissions in T1", Return = "Includes COMMUNITY_CONTENT_MANAGE")]
    public async Task FN010_02_UTCID02_ShowsOwnEffectivePermissions()
    {
        var effective = await new GetEffectivePermissionsQueryHandler(H.Authorization, _w.Admin, _w.Roles()).Handle(new(ScopeType.TENANT, _w.Tenant), default);

        Assert.Contains("COMMUNITY_CONTENT_MANAGE", effective.Permissions);
    }

    [Fact, UnitCase("FN-010-04", "UTCID01", "N", Pre = "Role CONTENT_EDITOR exists in T1", Input = "open the role", Return = "Role CONTENT_EDITOR, CUSTOM")]
    public async Task FN010_04_UTCID01_OpensRole()
    {
        var role = await new GetRoleQueryHandler(_w.Roles()).Handle(new(Editor), default);

        Assert.Equal("CONTENT_EDITOR", role.Code);
        Assert.Equal("CUSTOM", role.RoleType);
    }
}
