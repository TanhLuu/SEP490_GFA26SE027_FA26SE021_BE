using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization;

/// <summary>One account has one active authority globally, regardless of role or scope.</summary>
public static class ActiveRoleAssignmentPolicy
{
    // Called inside the RBAC transaction, after the target account lock when it already exists.
    // Expiry must change persisted status: PostgreSQL cannot use a moving clock in a unique-index predicate.
    public static async Task<AccountRoleAssignment?> CheckAsync(IAuthorizationStore store, Guid accountId,
        DateTimeOffset now, CancellationToken ct, AccountRoleAssignment? trustedRetry = null, bool explicitEffectiveFrom = false)
    {
        await store.ExpireAssignmentsAsync(accountId, now, ct);
        var active = await store.ActiveAssignmentAsync(accountId, ct);
        if (active is null) return null;
        if (trustedRetry is not null && active.RevokedAt is null && active.RoleId == trustedRetry.RoleId &&
            active.TargetScopeType == trustedRetry.TargetScopeType && active.TargetScopeId == trustedRetry.TargetScopeId)
        {
            // Preserve operator bootstrap's existing no-op for an already provisioned PLATFORM admin.
            var existingAdmin = trustedRetry.GrantSourceType == RoleGrantSourceType.BOOTSTRAP &&
                trustedRetry.TargetScopeType == ScopeType.PLATFORM && active.EffectiveFrom <= now;
            var sameSource = active.GrantSourceType == trustedRetry.GrantSourceType &&
                active.GrantSourceId == trustedRetry.GrantSourceId && active.ExpiresAt == trustedRetry.ExpiresAt &&
                (!explicitEffectiveFrom || active.EffectiveFrom == trustedRetry.EffectiveFrom);
            if (existingAdmin || sameSource) return active;
        }
        // Manual/invitation grants cannot reuse an occupied slot, even for the same role. Only trusted retries are idempotent.
        throw new IamException("ROLE_ALREADY_ASSIGNED", ErrorKind.Conflict);
    }
}
