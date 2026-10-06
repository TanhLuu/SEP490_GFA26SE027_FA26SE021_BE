using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.GrantRole;

public sealed class GrantRoleCommandHandler(RoleManagementService roles) : IRequestHandler<GrantRoleCommand, AssignmentView>
{
    public Task<AssignmentView> Handle(GrantRoleCommand request, CancellationToken cancellationToken)
        => roles.GrantAsync(request.Request, cancellationToken);
}
