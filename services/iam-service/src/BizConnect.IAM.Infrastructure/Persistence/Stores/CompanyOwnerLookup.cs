using BizConnect.IAM.Application.Features.CompanyOwners;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.IAM.Infrastructure.Persistence.Stores;
public sealed class CompanyOwnerLookup(IAMDbContext db, TimeProvider clock) : ICompanyOwnerLookup, ICompanyApplicantLookup
{
    public async Task<CompanyApplicantContact?> FindAsync(Guid accountId, CancellationToken ct)
        => await db.Accounts.AsNoTracking().Where(x => x.AccountId == accountId && x.Status == AccountStatus.ACTIVE && x.EmailVerifiedAt != null)
            .Select(x => new { x.Email, x.DisplayName }).SingleOrDefaultAsync(ct) is { } account ? new(account.Email, account.DisplayName) : null;
    public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(CompanyOwnerLookupInput input, CancellationToken ct)
        => ReadAsync(input.CompanyIds, input.EmailSearch, ct);
    public async Task<IReadOnlyList<CompanyOwnerAccount>> LookupCompanyAsync(Guid companyId, CancellationToken ct)
    {
        var owners = await (from grant in Grants([companyId])
                            join account in db.Accounts.AsNoTracking() on grant.AccountId equals account.AccountId
                            select new { account.AccountId, account.Email, account.DisplayName, account.Phone, account.Status, account.StatusReason })
            .Distinct().OrderBy(x => x.DisplayName).ThenBy(x => x.AccountId).ToArrayAsync(ct);
        return owners.Select(x => new CompanyOwnerAccount(x.AccountId, x.Email, x.DisplayName, x.Phone,
            x.Status.ToString(), x.StatusReason)).ToArray();
    }
    private IQueryable<Domain.Entities.AccountRoleAssignment> Grants(IReadOnlyList<Guid> companyIds)
    {
        var now = clock.GetUtcNow();
        return from grant in db.AccountRoleAssignments.AsNoTracking()
               join role in db.Roles.AsNoTracking() on grant.RoleId equals role.RoleId
               where grant.TargetScopeType == ScopeType.COMPANY && grant.TargetScopeId != null && companyIds.Contains(grant.TargetScopeId.Value)
                  && grant.Status == RoleAssignmentStatus.ACTIVE && grant.RevokedAt == null && grant.EffectiveFrom <= now
                  && (grant.ExpiresAt == null || grant.ExpiresAt > now)
                  && role.RoleType == RoleType.SYSTEM && role.Code == "BUSINESS_OWNER" && role.Status == RoleStatus.ACTIVE
               select grant;
    }
    private async Task<IReadOnlyList<CompanyOwnerRecipient>> ReadAsync(IReadOnlyList<Guid> companyIds, string? emailSearch, CancellationToken ct)
    {
        var term = emailSearch?.ToLowerInvariant();
        var query = from grant in Grants(companyIds)
                    join account in db.Accounts.AsNoTracking() on grant.AccountId equals account.AccountId
                    where account.Status == AccountStatus.ACTIVE && account.EmailVerifiedAt != null
                       && (term == null || account.Email.ToLower().Contains(term))
                    select new { CompanyId = grant.TargetScopeId!.Value, account.AccountId, account.Email, account.DisplayName, account.Phone };
        var owners = await query.Distinct().OrderBy(x => x.CompanyId).ThenBy(x => x.AccountId).ToArrayAsync(ct);
        return owners.Select(x => new CompanyOwnerRecipient(x.CompanyId, x.AccountId, x.Email, x.DisplayName, x.Phone)).ToArray();
    }
}
