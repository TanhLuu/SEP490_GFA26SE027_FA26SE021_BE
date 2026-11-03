using BizConnect.IAM.Application.Abstractions;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetEffectivePermissions;

public sealed class GetEffectivePermissionsQueryHandler(IScopedAuthorizationService authorization, ICurrentAccount current, RoleActions roles)
    : IRequestHandler<GetEffectivePermissionsQuery, EffectivePermissions>
{
    public async Task<EffectivePermissions> Handle(GetEffectivePermissionsQuery request, CancellationToken ct)
    {
        var scope = new Scope(request.ScopeType, request.ScopeId);
        ScopeRules.Validate(scope);
        return await authorization.EffectiveAsync(roles.Actor, current.SessionId, scope, ct);
    }
}
