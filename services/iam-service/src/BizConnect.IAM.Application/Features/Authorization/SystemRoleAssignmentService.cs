using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization;

/// <summary>Trusted-only provisioning of canonical system roles; no controller exposes this application port.</summary>
/// <remarks>Assignment changes, mandatory-admin stamp/session invalidation and events share the RBAC transaction.
/// Bootstrap and authenticated domain-event adapters reuse this policy instead of duplicating privilege logic.</remarks>
public sealed class SystemRoleAssignmentService(IAuthorizationStore store, IAccountLifecycleStore accounts, TimeProvider clock, ILastSuperAdminGuard lastAdmin) : ISystemRoleAssignmentService
{
    public Task<AssignmentView> GrantAsync(SystemRoleGrant request, CancellationToken ct = default) => store.TransactionAsync(async cancel =>
    {
        Source(request.Source);
        var scope = new Scope(request.TargetScopeType, request.TargetScopeId);
        if (!ScopeRules.SystemCompatible(request.RoleCode, scope)) throw new IamException("INVALID_SYSTEM_ROLE_SCOPE");
        var role = await store.SystemRoleAsync(request.RoleCode, cancel) ?? throw new IamException("SYSTEM_ROLE_NOT_FOUND", ErrorKind.NotFound);
        if (role.Status != RoleStatus.ACTIVE) throw new IamException("ROLE_INACTIVE");
        var account = await accounts.LockAccountAsync(request.AccountId, cancel);
        if (account is null) throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
        if (account.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null) throw new IamException("ACCOUNT_NOT_ELIGIBLE");
        var now = clock.GetUtcNow();
        var assignment = RoleManagementService.NewAssignment(request.AccountId, role.RoleId, scope, request.EffectiveFrom, request.ExpiresAt, request.Source, request.SourceId, now);
        var duplicate = await store.DuplicateAsync(request.AccountId, role.RoleId, scope, cancel);
        if (duplicate is not null)
        {
            if (duplicate.RevokedAt != null || duplicate.ExpiresAt <= now) throw new IamException("ROLE_ASSIGNMENT_ALREADY_EXISTS", ErrorKind.Conflict);
            // Operator bootstrap must not re-grant or invalidate sessions when another trusted source already provisioned the account.
            if (request.Source == RoleGrantSourceType.BOOTSTRAP && role.Code == "SUPER_ADMIN" && duplicate.EffectiveFrom <= now)
                return ScopeRules.View(duplicate);
            if (duplicate.GrantSourceType != request.Source || duplicate.GrantSourceId != request.SourceId || duplicate.ExpiresAt != assignment.ExpiresAt ||
                (request.EffectiveFrom.HasValue && duplicate.EffectiveFrom != assignment.EffectiveFrom)) throw new IamException("ROLE_ASSIGNMENT_ALREADY_EXISTS", ErrorKind.Conflict);
            return ScopeRules.View(duplicate);
        }
        store.Add(assignment);
        await InvalidateAdminSessionsAsync(account.AccountId, role.Code, now, cancel);
        Event("SystemRoleAssignmentGranted", assignment, role.Code, request.Source, null);
        if (request.Source == RoleGrantSourceType.BOOTSTRAP && role.Code == "SUPER_ADMIN")
            Event("SuperAdminBootstrapped", assignment, role.Code, request.Source, null);
        return ScopeRules.View(assignment);
    }, ct);
    public Task RevokeAsync(Guid assignmentId, RoleGrantSourceType source, string? reason, CancellationToken ct = default) => store.TransactionAsync(async cancel =>
    {
        Source(source); reason = RoleManagementService.Reason(reason);
        var assignment = await store.AssignmentAsync(assignmentId, cancel) ?? throw new IamException("RESOURCE_NOT_FOUND", ErrorKind.NotFound);
        var role = await store.RoleAsync(assignment.RoleId, cancel);
        if (role?.RoleType != RoleType.SYSTEM || role.OwnerScopeType != OwnerScopeType.PLATFORM || role.OwnerScopeId != null ||
            !ScopeRules.SystemCompatible(role.Code, new(assignment.TargetScopeType, assignment.TargetScopeId))) throw new IamException("INVALID_SYSTEM_ROLE_SCOPE");
        await accounts.LockAccountAsync(assignment.AccountId, cancel);
        if (assignment.Status == RoleAssignmentStatus.REVOKED) return false;
        if (role.Code == "SUPER_ADMIN") await lastAdmin.EnsureCanDisableAsync(assignment.AccountId, clock.GetUtcNow(), cancel);
        assignment.Status = RoleAssignmentStatus.REVOKED; assignment.RevokedAt = clock.GetUtcNow(); assignment.RevokeReason = reason;
        await InvalidateAdminSessionsAsync(assignment.AccountId, role.Code, clock.GetUtcNow(), cancel);
        Event("SystemRoleAssignmentRevoked", assignment, role.Code, source, reason);
        return true;
    }, ct);
    private static void Source(RoleGrantSourceType source)
    { if (source is not (RoleGrantSourceType.BOOTSTRAP or RoleGrantSourceType.DOMAIN_EVENT)) throw new IamException("INVALID_SYSTEM_ROLE_SOURCE"); }
    private async Task InvalidateAdminSessionsAsync(Guid accountId, string code, DateTimeOffset now, CancellationToken ct)
    {
        if (code is not ("SUPER_ADMIN" or "ASSOCIATION_ADMIN")) return;
        var state = await accounts.SecurityAsync(accountId, ct) ?? throw new IamException("ACCOUNT_NOT_ELIGIBLE");
        state.SecurityStamp = Guid.NewGuid();
        state.UpdatedAt = now;
        await accounts.RevokeSessionsAsync(accountId, "SYSTEM_ROLE_CHANGED", now, ct);
    }
    private void Event(string type, AccountRoleAssignment assignment, string code, RoleGrantSourceType source, string? reason) => accounts.AddEvent(new OutboxMessage
    {
        EventId = Guid.NewGuid(), EventType = type, AggregateType = "AccountRoleAssignment", AggregateId = assignment.AssignmentId,
        PayloadVersion = 1, OccurredAt = clock.GetUtcNow(), Status = OutboxMessageStatus.PENDING,
        Payload = JsonSerializer.SerializeToDocument(new { assignment.AssignmentId, assignment.AccountId, assignment.RoleId, RoleCode = code,
            assignment.TargetScopeType, assignment.TargetScopeId, assignment.EffectiveFrom, assignment.ExpiresAt, Source = source,
            assignment.GrantSourceId, Reason = reason })
    });
}
