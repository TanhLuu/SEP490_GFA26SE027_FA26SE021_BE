using BizConnect.IAM.Application.Features.B2B;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.IAM.Infrastructure.Persistence.Stores;
public sealed class CompanyRepresentationReader(IAMDbContext db, TimeProvider clock) : ICompanyRepresentationReader
{
    public async Task<CompanyRepresentation> ReadAsync(Guid company, Guid account, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var valid = company != Guid.Empty && account != Guid.Empty && await (from a in db.AccountRoleAssignments.AsNoTracking()
            join r in db.Roles.AsNoTracking() on a.RoleId equals r.RoleId
            join u in db.Accounts.AsNoTracking() on a.AccountId equals u.AccountId
            where a.AccountId == account && u.Status == AccountStatus.ACTIVE && u.EmailVerifiedAt != null &&
                a.TargetScopeType == ScopeType.COMPANY && a.TargetScopeId == company && a.Status == RoleAssignmentStatus.ACTIVE &&
                a.RevokedAt == null && a.EffectiveFrom <= now && (a.ExpiresAt == null || now < a.ExpiresAt) &&
                r.Status == RoleStatus.ACTIVE && r.RoleType == RoleType.SYSTEM && r.Code == "BUSINESS_OWNER" &&
                r.OwnerScopeType == OwnerScopeType.PLATFORM && r.OwnerScopeId == null select a.AssignmentId).AnyAsync(ct);
        return new(company, account, valid);
    }
}
