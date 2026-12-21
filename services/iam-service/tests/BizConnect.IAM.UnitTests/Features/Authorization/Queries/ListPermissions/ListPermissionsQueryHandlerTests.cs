using BizConnect.IAM.Application.Features.Authorization.Queries.ListPermissions;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Queries.ListPermissions;

/// <summary>
/// The tenant permission catalogue must exclude administration privileges while retaining business
/// permissions.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ListPermissionsQueryHandlerTests
{
    public static readonly string[] Reserved = ["iam.permissions.read", "iam.roles.read", "iam.roles.manage",
        "iam.role_permissions.manage", "iam.role_assignments.read", "iam.role_assignments.manage",
        "INSIGHTS_AUDIT_READ", "INSIGHTS_EXPORT", "TENANT_SUBSCRIPTION_MANAGE"];

    [Trait("Type", "N")]
    [Fact]
    public async Task TenantCatalogHidesAdministrationButKeepsBusinessPermissions()
    {
        var w = new AssociationWorld();
        var permissions = await new ListPermissionsQueryHandler(w.H.Rbac, w.Roles())
            .Handle(new(ScopeType.TENANT, w.Tenant), default);
        Assert.DoesNotContain(permissions, permission => Reserved.Contains(permission.Code));
        Assert.Contains(permissions, permission => permission.Code == "COMMUNITY_CONTENT_READ");
        Assert.Contains(permissions, permission => permission.Code == "INSIGHTS_REPORT_READ");
        Assert.Contains(permissions, permission => permission.Code == "BILLING_INVOICE_READ");
    }
}
