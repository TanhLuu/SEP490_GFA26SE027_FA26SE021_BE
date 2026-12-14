using BizConnect.IAM.Application.Abstractions;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetRole;

public sealed class GetRoleQueryHandler(IAuthorizationStore store, RoleActions roles, TimeProvider clock) : IRequestHandler<GetRoleQuery, RoleView>
{
    public async Task<RoleView> Handle(GetRoleQuery request, CancellationToken ct)
    {
        var role = await roles.RequireRoleAsync(request.RoleId, "iam.roles.read", ct, false);
        return ScopeRules.View(role) with { ActiveHolders = await store.ActiveHoldersAsync(role.RoleId, clock.GetUtcNow(), ct) };
    }
}
