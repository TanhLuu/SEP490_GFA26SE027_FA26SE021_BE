using BizConnect.IAM.Application.Features.Authorization.Commands.ReplaceRolePermissions;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Commands.ReplaceRolePermissions;

/// <summary>
/// Association roles cannot inherit administration or platform privileges. Enforce the permission count
/// limit.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ReplaceRolePermissionsCommandHandlerTests
{
    public static readonly string[] Reserved = ["iam.permissions.read", "iam.roles.read", "iam.roles.manage",
        "iam.role_permissions.manage", "iam.role_assignments.read", "iam.role_assignments.manage"];
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;
    private Guid Editor => _w.Editor.RoleId;

    private Task<RoleView> Permissions(params string[] codes) =>
        new ReplaceRolePermissionsCommandHandler(H.Rbac, _w.Roles(), H.Clock).Handle(new(Editor, new RolePermissionsRequest { PermissionCodes = codes.ToList(), Version = 0 }), default);

    [Trait("Type", "A")]
    [Fact]
    public async Task ReplacingCustomPermissionsRejectsAdministrationEvenWithLegacyCatalogFlags()
    {
        foreach (var code in Reserved)
        {
            var w = new AssociationWorld();
            var before = w.H.Rbac.RolePermissionCodes[w.Editor.RoleId].ToArray();

            await Expect.Failure(() => new ReplaceRolePermissionsCommandHandler(w.H.Rbac, w.Roles(), w.H.Clock)
                .Handle(new(w.Editor.RoleId, new RolePermissionsRequest { Version = 0, PermissionCodes = ["COMMUNITY_CONTENT_MANAGE", code] }), default),
                "PERMISSION_NOT_ASSIGNABLE");
            Assert.Equal(before, w.H.Rbac.RolePermissionCodes[w.Editor.RoleId]);
            Assert.Empty(w.H.Accounts.Events);
        }
    }

    [Trait("Type", "A")]
    [Fact]
    public Task PlatformPermissionCannotBeDelegated() => Expect.Failure(() => Permissions("iam.accounts.manage"), "PERMISSION_NOT_ASSIGNABLE");

    [Trait("Type", "A")]
    [Fact]
    public Task AtMost100Permissions() => Expect.Failure(() => Permissions(Enumerable.Range(0, 101).Select(i => $"P{i}").ToArray()), "INVALID_PERMISSIONS");
}
