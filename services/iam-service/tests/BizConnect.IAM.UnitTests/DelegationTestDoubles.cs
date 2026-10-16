using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.UnitTests;

internal sealed record TestActor(Guid AccountId, Guid SessionId) : ICurrentAccount
{
    public bool IsAuthenticated => true;
}

internal sealed class OwnedPermissions(params string[] owned) : IScopedAuthorizationService
{
    public Task<AuthorizationDecision> AuthorizeAsync(Guid account, Guid session, string permission, Scope scope, CancellationToken ct = default)
        => Task.FromResult(new AuthorizationDecision(owned.Contains(permission), "PERMISSION_DENIED"));
    public Task<EffectivePermissions> EffectiveAsync(Guid account, Guid session, Scope scope, CancellationToken ct = default)
        => throw new InvalidOperationException("Effective projection is not part of delegation validation.");
}

// Only ports reached by pre-write delegation checks are supplied. Unexpected access fails the test.
internal sealed class DelegationStore(Role role, IReadOnlyList<PermissionView> permissions, IReadOnlyList<AuthorizationPath>? paths = null,
    AccountRoleAssignment? assignment = null) : IAuthorizationStore
{
    public int PermissionWrites { get; private set; }
    private static Exception Unexpected() => new InvalidOperationException("Unexpected persistence operation in delegation validation.");
    public Task<T> TransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => work(ct);
    public Task<Role?> RoleAsync(Guid id, CancellationToken ct) => Task.FromResult<Role?>(id == role.RoleId ? role : null);
    public Task<IReadOnlyList<PermissionView>> PermissionsAsync(CancellationToken ct) => Task.FromResult(permissions);
    public Task<IReadOnlyList<ScopeType>> AssignedScopesAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<ScopeType>>(Array.Empty<ScopeType>());
    public Task ReplacePermissionsAsync(Role r, IReadOnlyList<string> codes, Guid actor, DateTimeOffset now, CancellationToken ct)
    { PermissionWrites++; return Task.CompletedTask; }
    public Task<AuthorizationSubject> SubjectAsync(Guid a, Guid s, CancellationToken ct) => throw Unexpected();
    public Task FlushAsync(CancellationToken ct) => throw Unexpected();
    public Task<IReadOnlyList<AuthorizationPath>> PathsAsync(Guid a, DateTimeOffset n, CancellationToken ct)
        => paths is null ? throw Unexpected() : Task.FromResult(paths);
    public Task<Role?> SystemRoleAsync(string c, CancellationToken ct) => throw Unexpected();
    public Task<bool> RoleCodeExistsAsync(string c, OwnerScopeType t, Guid? i, CancellationToken ct) => throw Unexpected();
    public Task<Page<RoleView>> RolesAsync(OwnerScopeType t, Guid? i, int p, int s, CancellationToken ct) => throw Unexpected();
    public Task<IReadOnlyList<PermissionView>> RolePermissionsAsync(Guid id, CancellationToken ct) => throw Unexpected();
    public Task<AccountRoleAssignment?> AssignmentAsync(Guid id, CancellationToken ct)
        => assignment is null ? throw Unexpected() : Task.FromResult<AccountRoleAssignment?>(id == assignment.AssignmentId ? assignment : null);
    public Task ExpireAssignmentsAsync(Guid a, DateTimeOffset n, CancellationToken ct) => throw Unexpected();
    public Task<AccountRoleAssignment?> ActiveAssignmentAsync(Guid a, CancellationToken ct) => throw Unexpected();
    public Task<Page<AssignmentView>> AssignmentsAsync(Scope s, Guid? a, Guid? r, RoleAssignmentStatus? st, int p, int z, CancellationToken ct, bool latest = false) => throw Unexpected();
    public void Add(Role r) => throw Unexpected();
    public void Add(AccountRoleAssignment a) => throw Unexpected();
    public void Touch(Role r, DateTimeOffset n) => throw Unexpected();
}

internal sealed class NoAccountWrites : IAccountLifecycleStore
{
    public int Events { get; private set; }
    private static Exception Unexpected() => new InvalidOperationException("Unexpected account access in delegation validation.");
    public void AddEvent(OutboxMessage message) => Events++;
    public Task<T> TransactionAsync<T>(Func<CancellationToken, Task<T>> w, CancellationToken ct) => throw Unexpected();
    public Task<Account?> FindByEmailAsync(string e, CancellationToken ct) => throw Unexpected();
    public Task<Account?> FindAccountAsync(Guid a, CancellationToken ct) => throw Unexpected();
    public Task<bool> WasProvisionedAsAssociationAdministratorAsync(Guid a, CancellationToken ct) => throw Unexpected();
    public Task<Account?> LockAccountAsync(Guid a, CancellationToken ct) => throw Unexpected();
    public Task<PasswordCredential?> CredentialAsync(Guid a, CancellationToken ct) => throw Unexpected();
    public Task<AccountSecurityState?> SecurityAsync(Guid a, CancellationToken ct) => throw Unexpected();
    public Task<AccountActionToken?> FindTokenAsync(byte[] h, AccountActionTokenPurpose p, CancellationToken ct) => throw Unexpected();
    public Task<bool> ConsumeAsync(byte[] h, AccountActionTokenPurpose p, DateTimeOffset n, CancellationToken ct) => throw Unexpected();
    public Task InvalidateAsync(Guid a, AccountActionTokenPurpose p, DateTimeOffset n, CancellationToken ct) => throw Unexpected();
    public Task<bool> RecentlyIssuedAsync(Guid a, AccountActionTokenPurpose p, DateTimeOffset n, CancellationToken ct) => throw Unexpected();
    public Task RevokeSessionsAsync(Guid a, string r, DateTimeOffset n, CancellationToken ct) => throw Unexpected();
    public void AddRegistration(Account a, AccountSecurityState s, PasswordCredential c) => throw Unexpected();
    public void AddToken(AccountActionToken t) => throw Unexpected();
}
