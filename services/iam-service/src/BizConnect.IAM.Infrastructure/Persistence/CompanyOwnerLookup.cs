using BizConnect.IAM.Application.Integration;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.IAM.Infrastructure.Persistence;
public sealed class CompanyOwnerLookup(IAMDbContext db, TimeProvider clock) : ICompanyOwnerLookup
{
    public async Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(CompanyOwnerLookupInput input, CancellationToken ct)
    {
        var now = clock.GetUtcNow(); var term = input.EmailSearch?.ToLowerInvariant();
        var query = from grant in db.AccountRoleAssignments.AsNoTracking()
                    join role in db.Roles.AsNoTracking() on grant.RoleId equals role.RoleId
                    join account in db.Accounts.AsNoTracking() on grant.AccountId equals account.AccountId
                    where grant.TargetScopeType == ScopeType.COMPANY && grant.TargetScopeId != null && input.CompanyIds.Contains(grant.TargetScopeId.Value)
                       && grant.Status == RoleAssignmentStatus.ACTIVE && grant.RevokedAt == null && grant.EffectiveFrom <= now
                       && (grant.ExpiresAt == null || grant.ExpiresAt > now)
                       && role.RoleType == RoleType.SYSTEM && role.Code == "BUSINESS_OWNER" && role.Status == RoleStatus.ACTIVE
                       && account.Status == AccountStatus.ACTIVE && account.EmailVerifiedAt != null
                       && (term == null || account.Email.ToLower().Contains(term))
                    select new { CompanyId = grant.TargetScopeId!.Value, account.AccountId, account.Email, account.DisplayName };
        var owners = await query.Distinct().OrderBy(x => x.CompanyId).ThenBy(x => x.AccountId).ToArrayAsync(ct);
        return owners.Select(x => new CompanyOwnerRecipient(x.CompanyId, x.AccountId, x.Email, x.DisplayName)).ToArray();
    }
}
