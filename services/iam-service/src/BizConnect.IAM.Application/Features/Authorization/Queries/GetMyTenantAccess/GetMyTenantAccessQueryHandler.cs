using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetMyTenantAccess;

// Self-only discovery. The current assignment selects scope; caller input never does.
public sealed class GetMyTenantAccessQueryHandler(IAuthorizationStore store, ICurrentAccount current,
    IScopedAuthorizationService authorization, TimeProvider clock) : IRequestHandler<GetMyTenantAccessQuery, EffectivePermissions?>
{
    public async Task<EffectivePermissions?> Handle(GetMyTenantAccessQuery request, CancellationToken ct)
    {
        var assignment = await store.ActiveAssignmentAsync(current.AccountId, ct);
        var now = clock.GetUtcNow();
        if (assignment is null || assignment.TargetScopeType != ScopeType.TENANT || assignment.TargetScopeId is null
            || assignment.TargetScopeId == Guid.Empty || assignment.RevokedAt is not null
            || assignment.EffectiveFrom > now || assignment.ExpiresAt <= now) return null;
        var role = await store.RoleAsync(assignment.RoleId, ct);
        if (role is null || role.Status != RoleStatus.ACTIVE) return null;
        var allowed = role.RoleType == RoleType.SYSTEM && role.Code == "ASSOCIATION_ADMIN"
            && role.OwnerScopeType == OwnerScopeType.PLATFORM && role.OwnerScopeId is null
            || role.RoleType == RoleType.CUSTOM && role.OwnerScopeType == OwnerScopeType.TENANT
            && role.OwnerScopeId == assignment.TargetScopeId;
        if (!allowed) return null;
        var result = await authorization.EffectiveAsync(current.AccountId, current.SessionId,
            new(ScopeType.TENANT, assignment.TargetScopeId), ct);
        return result.Roles.Count == 1 && result.Roles[0].Code == role.Code
            && result.Roles[0].Type == role.RoleType.ToString() ? result : null;
    }
}
