using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Persistence.Stores;

public sealed class AccountAdministrationStore(IAMDbContext db) : IAccountAdministrationStore, ILastSuperAdminGuard
{
    private IQueryable<AdminAccountView> Views(IQueryable<Account> query, DateTimeOffset now) => query.Select(a => new AdminAccountView(
        a.AccountId, a.Email, a.DisplayName, a.Phone, a.Status.ToString(), a.EmailVerifiedAt != null, a.CreationSource.ToString(), a.CreatedAt, a.UpdatedAt, a.Version,
        db.AccountSecurityStates.Where(s => s.AccountId == a.AccountId).Select(s => s.LastSuccessfulLoginAt).FirstOrDefault(),
        db.MfaFactors.Any(f => f.AccountId == a.AccountId && f.FactorType == MfaFactorType.TOTP && f.Status == MfaFactorStatus.ACTIVE && f.RevokedAt == null),
        db.Sessions.Count(s => s.AccountId == a.AccountId && s.RevokedAt == null && s.IdleExpiresAt > now && s.AbsoluteExpiresAt > now),
        a.StatusReason, a.StatusChangedAt,
        db.Accounts.Where(x => x.AccountId == a.StatusChangedByAccountId).Select(x => x.DisplayName).FirstOrDefault()));
    public async Task<Page<AdminAccountView>> ListAsync(string? search, AccountStatus? status, AccountCreationSource? source, bool? verified, int page, int size, DateTimeOffset now, CancellationToken ct)
    {
        var query = db.Accounts.AsNoTracking();
        if (search is not null) query = query.Where(a => a.Email.ToLower().Contains(search) || a.DisplayName.ToLower().Contains(search));
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);
        if (source.HasValue) query = query.Where(a => a.CreationSource == source);
        if (verified.HasValue) query = query.Where(a => (a.EmailVerifiedAt != null) == verified.Value);
        var count = await query.CountAsync(ct);
        var rows = await Views(query.OrderBy(a => a.CreatedAt).ThenBy(a => a.AccountId).Skip((page - 1) * size).Take(size), now).ToListAsync(ct);
        return new(rows, page, size, count);
    }
    public async Task<AdminAccountDetail?> DetailAsync(Guid id, DateTimeOffset now, CancellationToken ct)
    {
        var account = await Views(db.Accounts.AsNoTracking().Where(a => a.AccountId == id), now).SingleOrDefaultAsync(ct);
        if (account is null) return null;
        var state = await db.AccountSecurityStates.AsNoTracking().SingleOrDefaultAsync(s => s.AccountId == id, ct);
        var candidates = await (from a in db.AccountRoleAssignments.AsNoTracking() join r in db.Roles.AsNoTracking() on a.RoleId equals r.RoleId
            where a.AccountId == id && a.Status == RoleAssignmentStatus.ACTIVE && a.RevokedAt == null && a.EffectiveFrom <= now && (a.ExpiresAt == null || a.ExpiresAt > now) &&
                r.RoleType == RoleType.SYSTEM && r.Status == RoleStatus.ACTIVE && r.OwnerScopeType == OwnerScopeType.PLATFORM && r.OwnerScopeId == null
            select new { r.Code, a.TargetScopeType, a.TargetScopeId }).ToListAsync(ct);
        var roles = account.Status == "ACTIVE" && account.EmailVerified ? candidates.Where(x => ScopeRules.SystemCompatible(x.Code, new(x.TargetScopeType, x.TargetScopeId))).Select(x => x.Code).Distinct().Order().ToArray() : Array.Empty<string>();
        // Associations this account administers alone: locking it leaves them without an administrator.
        var administered = candidates.Where(x => x.Code == "ASSOCIATION_ADMIN" && x.TargetScopeType == ScopeType.TENANT && x.TargetScopeId != null)
            .Select(x => x.TargetScopeId!.Value).Distinct().ToArray();
        var shared = administered.Length == 0 ? [] : await (from a in db.AccountRoleAssignments.AsNoTracking()
                join r in db.Roles.AsNoTracking() on a.RoleId equals r.RoleId
                join other in db.Accounts.AsNoTracking() on a.AccountId equals other.AccountId
                where a.AccountId != id && a.TargetScopeType == ScopeType.TENANT && a.TargetScopeId != null && administered.Contains(a.TargetScopeId.Value)
                    && a.Status == RoleAssignmentStatus.ACTIVE && a.RevokedAt == null && a.EffectiveFrom <= now && (a.ExpiresAt == null || a.ExpiresAt > now)
                    && r.RoleType == RoleType.SYSTEM && r.Code == "ASSOCIATION_ADMIN" && r.Status == RoleStatus.ACTIVE && other.Status == AccountStatus.ACTIVE
                select a.TargetScopeId!.Value).Distinct().ToArrayAsync(ct);
        // Staff are added and removed by their association; the newest role tells them from administrators and owners.
        var staff = await (from a in db.AccountRoleAssignments.AsNoTracking() join r in db.Roles.AsNoTracking() on a.RoleId equals r.RoleId
            where a.AccountId == id orderby a.CreatedAt descending, a.EffectiveFrom descending
            select r.RoleType == RoleType.CUSTOM).FirstOrDefaultAsync(ct);
        return new(account, state?.FailedLoginCount ?? 0, state?.LockedUntil, state?.LastFailedLoginAt, state?.LastMfaFailureAt, roles,
            administered.Except(shared).Order().ToArray(), staff);
    }
    /// <summary>Current and historical administrator actions; legacy events keep their original reason and state.</summary>
    private static readonly string[] AdministrativeEvents =
        ["AccountLocked", "AccountUnlocked", "AccountSuspended", "AccountReactivated", "AccountDeactivated", "AccountHandedOver", "AccountSessionsForceRevoked",
         "MfaResetByAdministrator"];
    public async Task<IReadOnlyList<AccountStatusHistoryEntry>?> StatusHistoryAsync(Guid id, int limit, CancellationToken ct)
    {
        if (!await db.Accounts.AsNoTracking().AnyAsync(a => a.AccountId == id, ct)) return null;
        var rows = await db.OutboxMessages.AsNoTracking()
            .Where(x => x.AggregateType == "Account" && x.AggregateId == id && AdministrativeEvents.Contains(x.EventType))
            .OrderByDescending(x => x.OccurredAt).Take(limit).ToListAsync(ct);
        var entries = rows.Select(row =>
        {
            var payload = row.Payload.RootElement;
            var change = Property(payload, "change");
            return new AccountStatusHistoryEntry(row.EventId, row.EventType, row.OccurredAt, Guid(payload, "actorAccountId"), null,
                Text(payload, "reason"), change is { } c ? Text(c, "previousStatus") : null, change is { } d ? Text(d, "status") : null);
        }).ToList();
        var actors = entries.Where(e => e.ActorAccountId != null).Select(e => e.ActorAccountId!.Value).Distinct().ToArray();
        var names = actors.Length == 0 ? new Dictionary<Guid, string>() : await db.Accounts.AsNoTracking()
            .Where(a => actors.Contains(a.AccountId)).ToDictionaryAsync(a => a.AccountId, a => a.DisplayName, ct);
        return entries.Select(e => e with { ActorName = e.ActorAccountId is { } actor && names.TryGetValue(actor, out var name) ? name : null }).ToList();
    }
    private static System.Text.Json.JsonElement? Property(System.Text.Json.JsonElement element, string name)
    {
        if (element.ValueKind != System.Text.Json.JsonValueKind.Object) return null;
        foreach (var property in element.EnumerateObject())
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) return property.Value;
        return null;
    }
    private static string? Text(System.Text.Json.JsonElement element, string name) =>
        Property(element, name) is { ValueKind: System.Text.Json.JsonValueKind.String } value ? value.GetString() : null;
    private static Guid? Guid(System.Text.Json.JsonElement element, string name) =>
        Text(element, name) is { } text && System.Guid.TryParse(text, out var id) && id != System.Guid.Empty ? id : null;
    public Task<int> ActiveSessionsAsync(Guid id, DateTimeOffset now, CancellationToken ct) => db.Sessions.CountAsync(s => s.AccountId == id && s.RevokedAt == null && s.IdleExpiresAt > now && s.AbsoluteExpiresAt > now, ct);
    // Bootstrap and last-admin protection share the same active/verified/effective platform semantics.
    // MFA enrollment is deliberately absent: an admin awaiting enrollment must prevent another bootstrap.
    private IQueryable<Guid> UsableSuperAdmins(DateTimeOffset now) =>
        (from a in db.Accounts join grant in db.AccountRoleAssignments on a.AccountId equals grant.AccountId
            join role in db.Roles on grant.RoleId equals role.RoleId
            where a.Status == AccountStatus.ACTIVE && a.EmailVerifiedAt != null && grant.Status == RoleAssignmentStatus.ACTIVE && grant.RevokedAt == null &&
                grant.EffectiveFrom <= now && (grant.ExpiresAt == null || grant.ExpiresAt > now) && grant.TargetScopeType == ScopeType.PLATFORM && grant.TargetScopeId == null &&
                role.RoleType == RoleType.SYSTEM && role.Code == "SUPER_ADMIN" && role.Status == RoleStatus.ACTIVE && role.OwnerScopeType == OwnerScopeType.PLATFORM && role.OwnerScopeId == null
            select a.AccountId).Distinct();
    public Task<bool> HasAnySuperAdminAssignmentAsync(CancellationToken ct) =>
        (from grant in db.AccountRoleAssignments join role in db.Roles on grant.RoleId equals role.RoleId
            where role.Code == "SUPER_ADMIN" && role.RoleType == RoleType.SYSTEM
            select grant.AssignmentId).AnyAsync(ct);
    public Task<bool> HasUsableSuperAdminAsync(DateTimeOffset now, CancellationToken ct) => UsableSuperAdmins(now).AnyAsync(ct);
    public async Task EnsureCanDisableAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
    {
        // Caller holds the global RBAC transaction lock shared with bootstrap/grants/state changes.
        var usable = UsableSuperAdmins(now);
        if (await usable.AnyAsync(id => id == accountId, ct) && !await usable.AnyAsync(id => id != accountId, ct))
            throw new IamException("LAST_SUPER_ADMIN_PROTECTED", ErrorKind.Conflict);
    }
}
