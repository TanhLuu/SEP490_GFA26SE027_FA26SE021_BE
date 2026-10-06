using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.CreateRole;

public sealed class CreateRoleCommandHandler(RoleManagementService roles) : IRequestHandler<CreateRoleCommand, RoleView>
{
    public Task<RoleView> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
        => roles.CreateAsync(request.Request, cancellationToken);
}
