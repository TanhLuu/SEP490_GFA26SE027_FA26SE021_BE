using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.IAM.Infrastructure.Persistence.Stores;

public sealed class AuthorizationStore(IAMDbContext db) : IAuthorizationStore
{
    public Task FlushAsync(CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("A transaction is required before flushing IAM state.");
        return db.SaveChangesAsync(ct);
    }
    // A transaction-scoped cross-process lock serializes RBAC writes and delegation checks.
    internal static Task LockAsync(IAMDbContext db, CancellationToken ct) =>
        db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(194732815, 5)", ct);
    public async Task<T> TransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct)
    {
        // Inbox owns the outer transaction/savepoint. Joining preserves atomic role, session, Outbox and Inbox effects.
        // Acquire the same reentrant transaction lock even when joining, so all callers retain RBAC serialization.
        if (db.Database.CurrentTransaction is not null)
        {
            await LockAsync(db, ct);
            return await work(ct);
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await LockAsync(db, ct);
            var result = await work(ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException) { throw new IamException("CONCURRENCY_CONFLICT", ErrorKind.Conflict); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" } pg)
        { throw new IamException(pg.ConstraintName == "ux_account_email_lower" ? "ACCOUNT_ALREADY_EXISTS_USE_SIGN_IN" :
            pg.ConstraintName?.Contains("assign", StringComparison.OrdinalIgnoreCase) == true ? "ROLE_ALREADY_ASSIGNED" : "ROLE_CODE_ALREADY_EXISTS", ErrorKind.Conflict); }
        finally { db.ChangeTracker.Clear(); }
    }
    public async Task<AuthorizationSubject> SubjectAsync(Guid accountId, Guid sessionId, CancellationToken ct)
    {
        // One round trip on every authorization check. A session always has its account (fk_session_account_id).
        var row = await (from a in db.Accounts.AsNoTracking()
            where a.AccountId == accountId
            from s in db.Sessions.AsNoTracking().Where(s => s.SessionId == sessionId && s.AccountId == accountId).DefaultIfEmpty()
            select new
            {
                Active = a.Status == AccountStatus.ACTIVE && a.EmailVerifiedAt != null,
                Session = s,
                DeviceRevoked = s != null && s.DeviceId != null
                    && !db.Devices.Any(d => d.DeviceId == s.DeviceId && d.AccountId == accountId && d.RevokedAt == null)
            }).SingleOrDefaultAsync(ct);
        return row is null ? new(false, null) : new(row.Active && !row.DeviceRevoked, row.Session);
    }
    public async Task<IReadOnlyList<AuthorizationPath>> PathsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
    {
        var rows = await (from a in db.AccountRoleAssignments.AsNoTracking()
            join r in db.Roles.AsNoTracking() on a.RoleId equals r.RoleId
            join rp in db.RolePermissions.AsNoTracking() on r.RoleId equals rp.RoleId
            join p in db.Permissions.AsNoTracking() on rp.PermissionId equals p.PermissionId
            where a.AccountId == accountId && a.Status == RoleAssignmentStatus.ACTIVE && a.RevokedAt == null &&
                a.EffectiveFrom <= now && (a.ExpiresAt == null || a.ExpiresAt > now) && r.Status == RoleStatus.ACTIVE && p.Status == PermissionStatus.ACTIVE
            select new { Assignment = a, Role = r, Permission = p }).ToListAsync(ct);
        var ids = rows.Select(x => x.Permission.PermissionId).Distinct().ToArray();
        var scopes = await db.PermissionScopes.AsNoTracking().Where(x => ids.Contains(x.PermissionId)).ToListAsync(ct);
        return rows.Select(x => new AuthorizationPath(x.Assignment, x.Role, x.Permission,
            scopes.Where(s => s.PermissionId == x.Permission.PermissionId).Select(s => s.ScopeType).ToArray())).ToArray();
    }
    public async Task<IReadOnlyList<PermissionView>> PermissionsAsync(CancellationToken ct)
    {
        var permissions = await db.Permissions.AsNoTracking().OrderBy(p => p.Code).ToListAsync(ct);
        var scopes = await db.PermissionScopes.AsNoTracking().ToListAsync(ct);
        return permissions.Select(p => new PermissionView(p.Code, p.Name, p.Description, p.ServiceName,
            p.IsCustomAssignable && !ScopeRules.AdministrationPermission(p.Code),
            scopes.Where(s => s.PermissionId == p.PermissionId).Select(s => s.ScopeType).Order().ToArray(), p.Status.ToString())).ToArray();
    }
    public Task<Role?> RoleAsync(Guid id, CancellationToken ct) => db.Roles.SingleOrDefaultAsync(r => r.RoleId == id, ct);
    public Task<Role?> SystemRoleAsync(string code, CancellationToken ct) => db.Roles.SingleOrDefaultAsync(r => r.Code == code && r.RoleType == RoleType.SYSTEM && r.OwnerScopeType == OwnerScopeType.PLATFORM && r.OwnerScopeId == null, ct);
    public Task<bool> RoleCodeExistsAsync(string code, OwnerScopeType type, Guid? id, CancellationToken ct) => db.Roles.AnyAsync(r => r.Code == code && r.OwnerScopeType == type && r.OwnerScopeId == id, ct);
    public async Task<bool> RoleNameTakenAsync(string name, OwnerScopeType type, Guid? id, Guid? exceptRoleId, CancellationToken ct)
    {
        // Few roles per owner: compare in memory with the same normalization as RoleActions.Name.
        var names = await db.Roles.AsNoTracking().Where(r => r.OwnerScopeType == type && r.OwnerScopeId == id && r.RoleId != exceptRoleId)
            .Select(r => r.Name).ToListAsync(ct);
        var wanted = Normalize(name);
        return names.Any(n => Normalize(n) == wanted);
    }
    private static string Normalize(string name) => string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
    public Task<int> ActiveHoldersAsync(Guid roleId, DateTimeOffset now, CancellationToken ct) => db.AccountRoleAssignments.AsNoTracking()
        .CountAsync(a => a.RoleId == roleId && a.Status == RoleAssignmentStatus.ACTIVE && a.RevokedAt == null && (a.ExpiresAt == null || a.ExpiresAt > now), ct);
    public async Task<Page<RoleView>> RolesAsync(OwnerScopeType type, Guid? id, int page, int size, CancellationToken ct)
    {
        var query = db.Roles.AsNoTracking().Where(r => r.OwnerScopeType == type && r.OwnerScopeId == id);
        var count = await query.CountAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var rows = await query.OrderBy(r => r.Name).ThenBy(r => r.RoleId).Skip((page - 1) * size).Take(size)
            .Select(r => new
            {
                Role = r,
                Holders = db.AccountRoleAssignments.Count(a => a.RoleId == r.RoleId && a.Status == RoleAssignmentStatus.ACTIVE &&
                    a.RevokedAt == null && (a.ExpiresAt == null || a.ExpiresAt > now))
            }).ToListAsync(ct);
        return new(rows.Select(x => ScopeRules.View(x.Role) with { ActiveHolders = x.Holders }).ToArray(), page, size, count);
    }
    public async Task<IReadOnlyList<PermissionView>> RolePermissionsAsync(Guid id, CancellationToken ct)
    {
        var codes = await (from rp in db.RolePermissions.AsNoTracking() join p in db.Permissions.AsNoTracking() on rp.PermissionId equals p.PermissionId where rp.RoleId == id select p.Code).ToListAsync(ct);
        return (await PermissionsAsync(ct)).Where(p => codes.Contains(p.Code)).ToArray();
    }
    public async Task ReplacePermissionsAsync(Role role, IReadOnlyList<string> codes, Guid actorId, DateTimeOffset now, CancellationToken ct)
    {
        db.RolePermissions.RemoveRange(await db.RolePermissions.Where(x => x.RoleId == role.RoleId).ToListAsync(ct));
        // Flush deletes before re-adding composite keys, inside the same transaction.
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        db.Attach(role);
        foreach (var id in await db.Permissions.Where(p => codes.Contains(p.Code)).Select(p => p.PermissionId).ToListAsync(ct))
            db.RolePermissions.Add(new() { RoleId = role.RoleId, PermissionId = id, GrantedByAccountId = actorId, GrantedAt = now });
        Touch(role, now);
    }
    public async Task<IReadOnlyList<ScopeType>> AssignedScopesAsync(Guid roleId, CancellationToken ct) => await db.AccountRoleAssignments.AsNoTracking()
        .Where(a => a.RoleId == roleId && a.Status == RoleAssignmentStatus.ACTIVE && a.RevokedAt == null).Select(a => a.TargetScopeType).Distinct().ToListAsync(ct);
    public Task<AccountRoleAssignment?> AssignmentAsync(Guid id, CancellationToken ct) => db.AccountRoleAssignments.SingleOrDefaultAsync(a => a.AssignmentId == id, ct);
    public Task ExpireAssignmentsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("Assignment expiry requires the grant transaction.");
        return db.AccountRoleAssignments.Where(a => a.AccountId == accountId && a.Status == RoleAssignmentStatus.ACTIVE && a.ExpiresAt <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, RoleAssignmentStatus.EXPIRED).SetProperty(a => a.Version, a => a.Version + 1), ct);
    }
    public Task<AccountRoleAssignment?> ActiveAssignmentAsync(Guid accountId, CancellationToken ct) =>
        db.AccountRoleAssignments.AsNoTracking().SingleOrDefaultAsync(a => a.AccountId == accountId && a.Status == RoleAssignmentStatus.ACTIVE, ct);
    public async Task<Page<AssignmentView>> AssignmentsAsync(Scope scope, Guid? accountId, Guid? roleId, RoleAssignmentStatus? status, int page, int size, CancellationToken ct,
        bool latestPerAccount = false, string? search = null)
    {
        var query = db.AccountRoleAssignments.AsNoTracking().Where(a => a.TargetScopeType == scope.Type && a.TargetScopeId == scope.Id);
        if (latestPerAccount)
            query = query.Where(a => !db.AccountRoleAssignments.Any(n => n.AccountId == a.AccountId && n.TargetScopeType == a.TargetScopeType &&
                n.TargetScopeId == a.TargetScopeId && n.CreatedAt > a.CreatedAt));
        if (accountId.HasValue) query = query.Where(a => a.AccountId == accountId);
        if (roleId.HasValue) query = query.Where(a => a.RoleId == roleId);
        if (status.HasValue) query = query.Where(a => a.Status == status);
        if (search is not null)
            query = query.Where(a => db.Accounts.Any(x => x.AccountId == a.AccountId &&
                (x.DisplayName.ToLower().Contains(search) || x.Email.ToLower().Contains(search))));
        var count = await query.CountAsync(ct);
        var ordered = latestPerAccount
            ? query.OrderBy(a => a.Status == RoleAssignmentStatus.ACTIVE ? 0 : 1).ThenByDescending(a => a.CreatedAt).ThenBy(a => a.AssignmentId)
            : query.OrderBy(a => a.CreatedAt).ThenBy(a => a.AssignmentId);
        var rows = await ordered.Skip((page - 1) * size).Take(size).ToListAsync(ct);
        var accountIds = rows.Select(x => x.AccountId).Concat(rows.Where(x => x.RevokedByAccountId.HasValue).Select(x => x.RevokedByAccountId!.Value)).Distinct().ToArray();
        var roleIds = rows.Select(x => x.RoleId).Distinct().ToArray();
        var names = await db.Accounts.AsNoTracking().Where(x => accountIds.Contains(x.AccountId)).ToDictionaryAsync(x => x.AccountId, x => new { x.DisplayName, x.Email, x.Status }, ct);
        var roles = await db.Roles.AsNoTracking().Where(x => roleIds.Contains(x.RoleId)).ToDictionaryAsync(x => x.RoleId, x => new { x.Name, x.RoleType }, ct);
        // A reset also issues a temporary password. Keep the same enrollment check as UpdateStaffEmail.
        var holders = rows.Select(x => x.AccountId).Distinct().ToArray();
        var awaiting = await db.PasswordCredentials.AsNoTracking().Where(x => holders.Contains(x.AccountId) && x.MustChangePassword)
            .Select(x => new { x.AccountId, Enrolled = db.MfaFactors.Any(f => f.AccountId == x.AccountId && f.VerifiedAt != null) })
            .ToDictionaryAsync(x => x.AccountId, x => x.Enrolled, ct);
        return new(rows.Select(x =>
        {
            var account = names.GetValueOrDefault(x.AccountId);
            var role = roles.GetValueOrDefault(x.RoleId);
            return ScopeRules.View(x) with
            {
                AccountName = account?.DisplayName, AccountEmail = account?.Email, AccountStatus = account?.Status.ToString(),
                RoleName = role?.Name, RoleType = role?.RoleType.ToString(),
                RevokedByAccountName = x.RevokedByAccountId is { } id ? names.GetValueOrDefault(id)?.DisplayName : null,
                AwaitingFirstPassword = awaiting.ContainsKey(x.AccountId),
                CanUpdateStaffEmail = x.Status == RoleAssignmentStatus.ACTIVE && account?.Status == AccountStatus.ACTIVE
                    && awaiting.TryGetValue(x.AccountId, out var enrolled) && !enrolled
            };
        }).ToArray(), page, size, count);
    }
    public void Add(Role role) => db.Roles.Add(role);
    public void Add(AccountRoleAssignment assignment) => db.AccountRoleAssignments.Add(assignment);
    public void Touch(Role role, DateTimeOffset now)
    { role.UpdatedAt = now; db.Entry(role).Property(r => r.UpdatedAt).IsModified = true; }
}
