using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.SetRoleActive;

public sealed class SetRoleActiveCommandHandler(RoleManagementService roles) : IRequestHandler<SetRoleActiveCommand, RoleView>
{
    public Task<RoleView> Handle(SetRoleActiveCommand request, CancellationToken cancellationToken)
        => roles.SetActiveAsync(request.RoleId, request.Request, request.Active, cancellationToken);
}
