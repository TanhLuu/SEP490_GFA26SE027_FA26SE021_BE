using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetMyCompanyAccess;

public sealed class GetMyCompanyAccessQueryHandler(IAuthorizationStore store, ICurrentAccount current,
    IScopedAuthorizationService authorization, TimeProvider clock) : IRequestHandler<GetMyCompanyAccessQuery, EffectivePermissions?>
{
    public async Task<EffectivePermissions?> Handle(GetMyCompanyAccessQuery request, CancellationToken ct)
    {
        var assignment = await store.ActiveAssignmentAsync(current.AccountId, ct);
        var now = clock.GetUtcNow();
        if (assignment is null || assignment.TargetScopeType != ScopeType.COMPANY || assignment.TargetScopeId is null
            || assignment.RevokedAt is not null || assignment.EffectiveFrom > now || assignment.ExpiresAt <= now) return null;
        var role = await store.RoleAsync(assignment.RoleId, ct);
        if (role?.RoleType != RoleType.SYSTEM || role.Code != "BUSINESS_OWNER" || role.Status != RoleStatus.ACTIVE
            || role.OwnerScopeType != OwnerScopeType.PLATFORM || role.OwnerScopeId is not null) return null;
        var result = await authorization.EffectiveAsync(current.AccountId, current.SessionId,
            new(ScopeType.COMPANY, assignment.TargetScopeId), ct);
        return result.Roles.Any(x => x.Code == "BUSINESS_OWNER" && x.Type == "SYSTEM") ? result : null;
    }
}
