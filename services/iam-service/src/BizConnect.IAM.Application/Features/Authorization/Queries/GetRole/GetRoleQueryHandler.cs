using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetRole;

public sealed class GetRoleQueryHandler(RoleActions roles) : IRequestHandler<GetRoleQuery, RoleView>
{
    public async Task<RoleView> Handle(GetRoleQuery request, CancellationToken ct)
        => ScopeRules.View(await roles.RequireRoleAsync(request.RoleId, "iam.roles.read", ct, false));
}
