using BizConnect.IAM.Application.Features.Authorization.Commands.ReplaceRolePermissions;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetRolePermissions;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Queries.GetRolePermissions;

public sealed class GetRolePermissionsQueryHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;
    private Guid Editor => _w.Editor.RoleId;

    private Task<RoleView> Permissions(params string[] codes) =>
        new ReplaceRolePermissionsCommandHandler(H.Rbac, _w.Roles(), H.Clock).Handle(new(Editor, new RolePermissionsRequest { PermissionCodes = codes.ToList(), Version = 0 }), default);

    [Fact]
    public async Task ShowsRolePermissions()
    {
        await Permissions("COMMUNITY_CONTENT_MANAGE", "COMMUNITY_EVENT_MANAGE");

        var permissions = await new GetRolePermissionsQueryHandler(H.Rbac, _w.Roles()).Handle(new(Editor), default);

        Assert.Equal(2, permissions.Count);
    }
}
