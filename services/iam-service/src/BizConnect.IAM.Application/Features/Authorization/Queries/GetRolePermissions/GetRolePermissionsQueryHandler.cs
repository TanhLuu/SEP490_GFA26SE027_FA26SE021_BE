using BizConnect.IAM.Application.Abstractions;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetRolePermissions;

public sealed class GetRolePermissionsQueryHandler(IAuthorizationStore store, RoleActions roles)
    : IRequestHandler<GetRolePermissionsQuery, IReadOnlyList<PermissionView>>
{
    public async Task<IReadOnlyList<PermissionView>> Handle(GetRolePermissionsQuery request, CancellationToken ct)
    {
        await roles.RequireRoleAsync(request.RoleId, "iam.roles.read", ct, false);
        return await store.RolePermissionsAsync(request.RoleId, ct);
    }
}
