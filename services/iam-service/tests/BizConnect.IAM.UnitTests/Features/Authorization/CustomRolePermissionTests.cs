using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authorization.Commands.ReplaceRolePermissions;
using BizConnect.IAM.Application.Features.Authorization.Queries.ListPermissions;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization;

public sealed class CustomRolePermissionTests
{
    public static readonly string[] Reserved = ["iam.permissions.read", "iam.roles.read", "iam.roles.manage",
        "iam.role_permissions.manage", "iam.role_assignments.read", "iam.role_assignments.manage"];
    public static IEnumerable<object[]> ReservedCases => Reserved.Select(code => new object[] { code });

    [Theory, MemberData(nameof(ReservedCases))]
    public async Task Replacing_custom_permissions_rejects_administration_even_with_legacy_catalog_flags(string code)
    {
        var w = new AssociationWorld();
        var before = w.H.Rbac.RolePermissionCodes[w.Editor.RoleId].ToArray();
        await Expect.Failure(() => new ReplaceRolePermissionsCommandHandler(w.H.Rbac, w.Roles(), w.H.Clock)
            .Handle(new(w.Editor.RoleId, new RolePermissionsRequest { Version = 0, PermissionCodes = ["COMMUNITY_CONTENT_MANAGE", code] }), default),
            "PERMISSION_NOT_ASSIGNABLE");
        Assert.Equal(before, w.H.Rbac.RolePermissionCodes[w.Editor.RoleId]);
        Assert.Empty(w.H.Accounts.Events);
    }

    [Theory, MemberData(nameof(ReservedCases))]
    public async Task Creating_staff_rejects_a_role_with_legacy_administration_grants(string code)
    {
        var w = new AssociationWorld();
        w.H.Rbac.RolePermissionCodes[w.Editor.RoleId].Add(code);
        await Expect.Failure(() => w.CreateStaff(), "PERMISSION_NOT_ASSIGNABLE");
        Assert.Empty(w.H.Accounts.Events);
    }

    [Fact]
    public async Task Tenant_catalog_hides_administration_but_keeps_business_permissions()
    {
        var w = new AssociationWorld();
        var permissions = await new ListPermissionsQueryHandler(w.H.Rbac, w.Roles())
            .Handle(new(ScopeType.TENANT, w.Tenant), default);
        Assert.DoesNotContain(permissions, permission => Reserved.Contains(permission.Code));
        Assert.Contains(permissions, permission => permission.Code == "COMMUNITY_CONTENT_READ");
        Assert.Contains(permissions, permission => permission.Code == "INSIGHTS_REPORT_READ");
    }
}
