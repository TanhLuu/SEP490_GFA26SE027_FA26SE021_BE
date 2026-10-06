using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.ReplaceRolePermissions;

public sealed class ReplaceRolePermissionsCommandHandler(RoleManagementService roles) : IRequestHandler<ReplaceRolePermissionsCommand, RoleView>
{
    public Task<RoleView> Handle(ReplaceRolePermissionsCommand request, CancellationToken cancellationToken)
        => roles.ReplacePermissionsAsync(request.RoleId, request.Request, cancellationToken);
}
