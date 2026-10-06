using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetEffectivePermissions;

public sealed class GetEffectivePermissionsQueryHandler(RoleManagementService roles) : IRequestHandler<GetEffectivePermissionsQuery, EffectivePermissions>
{
    public Task<EffectivePermissions> Handle(GetEffectivePermissionsQuery request, CancellationToken cancellationToken)
        => roles.EffectiveAsync(new(request.ScopeType, request.ScopeId), cancellationToken);
}
