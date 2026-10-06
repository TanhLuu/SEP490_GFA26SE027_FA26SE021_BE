using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.ListPermissions;

public sealed class ListPermissionsQueryHandler(RoleManagementService roles) : IRequestHandler<ListPermissionsQuery, IReadOnlyList<PermissionView>>
{
    public Task<IReadOnlyList<PermissionView>> Handle(ListPermissionsQuery request, CancellationToken cancellationToken)
        => roles.PermissionsAsync(new(request.ScopeType, request.ScopeId), cancellationToken);
}
