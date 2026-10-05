using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Abstractions;

/// <summary>Asks the authoritative Company/Membership integration whether a unit belongs to a tenant; unknown means false.</summary>
/// <remarks>External UUIDs are not evidence of membership. IAM must not read the owner's database.</remarks>
public interface IScopeRelationshipValidator
{
    Task<bool> IsUnitWithinTenantAsync(Guid unitId, Guid tenantId, CancellationToken ct);
}
/// <summary>Evaluates active role-permission paths, target scope and current MFA/session state; denies missing evidence.</summary>
public interface IScopedAuthorizationService
{
    Task<AuthorizationDecision> AuthorizeAsync(Guid accountId, Guid sessionId, string permission, Scope scope, CancellationToken ct = default);
    Task<EffectivePermissions> EffectiveAsync(Guid accountId, Guid sessionId, Scope scope, CancellationToken ct = default);
}
/// <summary>Trusted bootstrap/domain-event port for canonical system roles; never expose as generic public grant API.</summary>
public interface ISystemRoleAssignmentService
{
    Task<AssignmentView> GrantAsync(SystemRoleGrant request, CancellationToken ct = default);
    Task RevokeAsync(Guid assignmentId, RoleGrantSourceType source, string? reason, CancellationToken ct = default);
}
/// <summary>Idempotently installs the canonical IAM catalog without creating accounts or external ownership records.</summary>
public interface IAuthorizationSeeder { Task SeedAsync(CancellationToken ct = default); }
public sealed record AuthorizationPath(AccountRoleAssignment Assignment, Role Role, Permission Permission, IReadOnlyList<ScopeType> Scopes);
public sealed record AuthorizationSubject(bool Active, Session? Session);
/// <summary>Serializes delegation checks and RBAC writes within one local transaction, including emitted Outbox events.</summary>
public interface IAuthorizationStore
{
    Task<T> TransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct);
    /// <summary>Flushes pending IAM state inside the owned transaction without committing it.</summary>
    Task FlushAsync(CancellationToken ct);
    Task<AuthorizationSubject> SubjectAsync(Guid accountId, Guid sessionId, CancellationToken ct);
    Task<IReadOnlyList<AuthorizationPath>> PathsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<PermissionView>> PermissionsAsync(CancellationToken ct);
    Task<Role?> RoleAsync(Guid id, CancellationToken ct);
    Task<Role?> SystemRoleAsync(string code, CancellationToken ct);
    Task<bool> RoleCodeExistsAsync(string code, OwnerScopeType type, Guid? id, CancellationToken ct);
    Task<Page<RoleView>> RolesAsync(OwnerScopeType type, Guid? id, int page, int size, CancellationToken ct);
    Task<IReadOnlyList<PermissionView>> RolePermissionsAsync(Guid id, CancellationToken ct);
    Task ReplacePermissionsAsync(Role role, IReadOnlyList<string> codes, Guid actorId, DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<ScopeType>> AssignedScopesAsync(Guid roleId, CancellationToken ct);
    Task<AccountRoleAssignment?> AssignmentAsync(Guid id, CancellationToken ct);
    Task ExpireAssignmentsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
    Task<AccountRoleAssignment?> ActiveAssignmentAsync(Guid accountId, CancellationToken ct);
    Task<AccountRoleAssignment?> DuplicateAsync(Guid accountId, Guid roleId, Scope scope, CancellationToken ct);
    Task<Page<AssignmentView>> AssignmentsAsync(Scope scope, Guid? accountId, Guid? roleId, RoleAssignmentStatus? status, int page, int size, CancellationToken ct);
    void Add(Role role);
    void Add(AccountRoleAssignment assignment);
    void Touch(Role role, DateTimeOffset now);
}
