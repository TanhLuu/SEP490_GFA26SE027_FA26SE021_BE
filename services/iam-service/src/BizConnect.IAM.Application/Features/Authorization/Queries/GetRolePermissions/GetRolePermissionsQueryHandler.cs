using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetRolePermissions;

public sealed class GetRolePermissionsQueryHandler(RoleManagementService roles) : IRequestHandler<GetRolePermissionsQuery, IReadOnlyList<PermissionView>>
{
    public Task<IReadOnlyList<PermissionView>> Handle(GetRolePermissionsQuery request, CancellationToken cancellationToken)
        => roles.GetRolePermissionsAsync(request.RoleId, cancellationToken);
}
