using System.Data;
using BizConnect.IAM.Application.Features.Community.Queries;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.IAM.Infrastructure.Persistence;
public sealed class CommunityAccountReader(IAMDbContext db, TimeProvider clock) : ICommunityAccountReader
{
    public async Task<AccountTargetContext> ReadAsync(Guid tenant, Guid account, CancellationToken ct) =>
        (await BatchAsync(tenant, [account], ct)).Accounts.Single();
    public async Task<AccountTargetBatch> BatchAsync(Guid tenant, IReadOnlyList<Guid> accounts, CancellationToken ct)
    {
        if (tenant == Guid.Empty || accounts is null || accounts.Count is < 1 or > 100 || accounts.Contains(Guid.Empty))
            throw new IamException("INVALID_COMMUNITY_ACCOUNT_TARGETS");
        var ids = accounts.Distinct().ToArray();
        await using var tx = await db.Database.BeginTransactionAsync(db.Database.IsNpgsql() ? IsolationLevel.RepeatableRead : IsolationLevel.Serializable, ct);
        var usable = await db.Accounts.AsNoTracking().Where(x => ids.Contains(x.AccountId) && x.Status == AccountStatus.ACTIVE && x.EmailVerifiedAt != null).Select(x => x.AccountId).ToArrayAsync(ct);
        var now = clock.GetUtcNow();
        var assignments = await (from a in db.AccountRoleAssignments.AsNoTracking() join r in db.Roles.AsNoTracking() on a.RoleId equals r.RoleId
            where usable.Contains(a.AccountId) && a.Status == RoleAssignmentStatus.ACTIVE && a.RevokedAt == null && a.EffectiveFrom <= now && (a.ExpiresAt == null || now < a.ExpiresAt) && r.Status == RoleStatus.ACTIVE
            orderby a.AccountId, a.AssignmentId
            select new { a.AccountId, a.TargetScopeType, a.TargetScopeId, r.Code, r.RoleType, r.OwnerScopeType, r.OwnerScopeId }).Take(201).ToArrayAsync(ct);
        if (assignments.Length > 200) throw new IamException("COMMUNITY_ACCOUNT_LOOKUP_UNAVAILABLE", ErrorKind.Unavailable);
        var results = ids.Select(account =>
        {
            var grants = assignments.Where(x => x.AccountId == account).ToArray();
            var grant = grants.Length == 1 ? grants[0] : null;
            var scoped = grant?.TargetScopeType == ScopeType.TENANT && grant.TargetScopeId == tenant &&
                (grant.RoleType == RoleType.CUSTOM && grant.OwnerScopeType == OwnerScopeType.TENANT && grant.OwnerScopeId == tenant || grant.RoleType == RoleType.SYSTEM && grant.OwnerScopeType == OwnerScopeType.PLATFORM && grant.OwnerScopeId == null && grant.Code == "ASSOCIATION_ADMIN");
            var company = grant?.TargetScopeType == ScopeType.COMPANY && grant.RoleType == RoleType.SYSTEM && grant.OwnerScopeType == OwnerScopeType.PLATFORM && grant.OwnerScopeId == null && grant.Code == "BUSINESS_OWNER" ? grant.TargetScopeId : null;
            return new AccountTargetContext(tenant, account, usable.Contains(account), scoped, company);
        }).ToArray();
        await tx.CommitAsync(ct); return new(tenant, results);
    }
}
