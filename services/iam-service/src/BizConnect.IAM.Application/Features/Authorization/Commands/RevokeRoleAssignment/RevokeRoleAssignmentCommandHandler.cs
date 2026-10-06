using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.RevokeRoleAssignment;

public sealed class RevokeRoleAssignmentCommandHandler(RoleManagementService roles) : IRequestHandler<RevokeRoleAssignmentCommand, AssignmentView>
{
    public Task<AssignmentView> Handle(RevokeRoleAssignmentCommand request, CancellationToken cancellationToken)
        => roles.RevokeAsync(request.AssignmentId, request.Request, cancellationToken);
}
