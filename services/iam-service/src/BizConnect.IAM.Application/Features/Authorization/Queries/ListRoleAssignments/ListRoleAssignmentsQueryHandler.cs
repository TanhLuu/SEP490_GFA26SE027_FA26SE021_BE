using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.ListRoleAssignments;

public sealed class ListRoleAssignmentsQueryHandler(RoleManagementService roles) : IRequestHandler<ListRoleAssignmentsQuery, Page<AssignmentView>>
{
    public Task<Page<AssignmentView>> Handle(ListRoleAssignmentsQuery request, CancellationToken cancellationToken)
        => roles.AssignmentsAsync(new(request.ScopeType, request.ScopeId), request.AccountId, request.RoleId, request.Status, request.PageNumber, request.PageSize, cancellationToken);
}
