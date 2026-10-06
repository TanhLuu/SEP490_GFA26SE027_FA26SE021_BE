using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetRole;

public sealed class GetRoleQueryHandler(RoleManagementService roles) : IRequestHandler<GetRoleQuery, RoleView>
{
    public Task<RoleView> Handle(GetRoleQuery request, CancellationToken cancellationToken)
        => roles.GetAsync(request.RoleId, cancellationToken);
}
