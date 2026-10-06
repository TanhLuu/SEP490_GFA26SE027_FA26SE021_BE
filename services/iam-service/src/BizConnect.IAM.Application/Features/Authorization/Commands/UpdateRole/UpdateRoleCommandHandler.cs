using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.UpdateRole;

public sealed class UpdateRoleCommandHandler(RoleManagementService roles) : IRequestHandler<UpdateRoleCommand, RoleView>
{
    public Task<RoleView> Handle(UpdateRoleCommand request, CancellationToken cancellationToken)
        => roles.UpdateAsync(request.RoleId, request.Request, cancellationToken);
}
