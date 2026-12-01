using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization;

/// <summary>Combines live subject/MFA validity with effective role-permission paths; missing or unverifiable scope evidence denies access.</summary>
public sealed class ScopedAuthorizationService(IAuthorizationStore store, ScopeRules rules, TimeProvider clock, IMfaRequirementEvaluator mfaPolicy, ITenantMutationGate? tenants = null) : IScopedAuthorizationService
{
    public async Task<AuthorizationDecision> AuthorizeAsync(Guid accountId, Guid sessionId, string permission, Scope scope, CancellationToken ct = default)
    {
        var result = await EvaluateAsync(accountId, sessionId, scope, ct);
        if (!result.Permissions.Contains(permission)) return new(false, result.Reason);
        if (scope.Type == ScopeType.TENANT && scope.Id is { } tenant && !permission.EndsWith(".read", StringComparison.Ordinal))
        {
            var denial = tenants is null ? "TENANT_STATUS_UNAVAILABLE" : await tenants.DenialAsync(tenant, ct);
            if (denial is not null) return new(false, denial);
        }
        return new(true, "ALLOWED");
    }

    public async Task<EffectivePermissions> EffectiveAsync(Guid accountId, Guid sessionId, Scope scope, CancellationToken ct = default)
    {
        var result = await EvaluateAsync(accountId, sessionId, scope, ct);
        return new(scope.Type, scope.Id, result.Roles, result.Permissions, result.Mfa);
    }

    private async Task<Evaluation> EvaluateAsync(Guid accountId, Guid sessionId, Scope scope, CancellationToken ct)
    {
        if (!ScopeRules.Valid(scope)) return new("INVALID_SCOPE");
        var subject = await store.SubjectAsync(accountId, sessionId, ct);
        var now = clock.GetUtcNow();
        if (!subject.Active || subject.Session is not { RevokedAt: null } session || session.AccountId != accountId || session.SessionId != sessionId ||
            session.IdleExpiresAt <= now || session.AbsoluteExpiresAt <= now) return new("INVALID_SUBJECT");
        var paths = await store.PathsAsync(accountId, now, ct);
        var mfa = session.MfaVerifiedAt is { } verified && verified <= now;
        var mandatory = (await mfaPolicy.EvaluateAsync(accountId, now, ct)).RequiredByPolicy;
        if (mandatory && !mfa) return new("MFA_REQUIRED");
        var permissions = new HashSet<string>(StringComparer.Ordinal);
        var roles = new HashSet<EffectiveRole>();
        foreach (var path in paths)
        {
            // Keep the application boundary defensive even if a future store adapter returns broader rows.
            if (!ScopeRules.Effective(path, accountId, now)) continue;
            if (!path.Scopes.Contains(scope.Type) || !await rules.CoversAsync(path.Role,
                new(path.Assignment.TargetScopeType, path.Assignment.TargetScopeId), scope, ct)) continue;
            permissions.Add(path.Permission.Code);
            roles.Add(new(path.Role.Code, path.Role.RoleType.ToString(), path.Role.Name));
        }
        return new("PERMISSION_DENIED", permissions.Order().ToArray(), roles.OrderBy(x => x.Code).ToArray(), mfa);
    }
    private sealed record Evaluation(string Reason, IReadOnlyList<string> Permissions, IReadOnlyList<EffectiveRole> Roles, bool Mfa)
    {
        public Evaluation(string reason) : this(reason, Array.Empty<string>(), Array.Empty<EffectiveRole>(), false) { }
    }
}
