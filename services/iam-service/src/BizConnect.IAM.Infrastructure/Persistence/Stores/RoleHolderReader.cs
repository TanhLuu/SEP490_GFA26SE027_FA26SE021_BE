using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Persistence.Stores;

public sealed class RoleHolderReader(IAMDbContext db) : IRoleHolderReader
{
    public Task<Guid[]> ActiveHoldersAsync(string roleCode, ScopeType scope, Guid? scopeId, DateTimeOffset now, int limit, CancellationToken ct) =>
        (from assignment in db.AccountRoleAssignments.AsNoTracking()
            join role in db.Roles.AsNoTracking() on assignment.RoleId equals role.RoleId
            join account in db.Accounts.AsNoTracking() on assignment.AccountId equals account.AccountId
            where assignment.Status == RoleAssignmentStatus.ACTIVE && assignment.RevokedAt == null
                && assignment.TargetScopeType == scope && (scopeId == null ? assignment.TargetScopeId == null : assignment.TargetScopeId == scopeId)
                && assignment.EffectiveFrom <= now && (assignment.ExpiresAt == null || assignment.ExpiresAt > now)
                && role.RoleType == RoleType.SYSTEM && role.Status == RoleStatus.ACTIVE && role.Code == roleCode
                && role.OwnerScopeType == OwnerScopeType.PLATFORM && role.OwnerScopeId == null && account.Status == AccountStatus.ACTIVE
            select account.AccountId).Distinct().OrderBy(x => x).Take(limit).ToArrayAsync(ct);
}
