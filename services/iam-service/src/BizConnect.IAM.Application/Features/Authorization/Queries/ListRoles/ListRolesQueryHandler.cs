using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.ListRoles;

public sealed class ListRolesQueryHandler(RoleManagementService roles) : IRequestHandler<ListRolesQuery, Page<RoleView>>
{
    public Task<Page<RoleView>> Handle(ListRolesQuery request, CancellationToken cancellationToken)
        => roles.ListAsync(request.OwnerScopeType, request.OwnerScopeId, request.PageNumber, request.PageSize, cancellationToken);
}
