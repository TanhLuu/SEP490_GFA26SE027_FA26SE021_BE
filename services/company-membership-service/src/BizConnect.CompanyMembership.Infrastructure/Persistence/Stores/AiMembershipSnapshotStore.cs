using System.Data;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;

using BizConnect.CompanyMembership.Application.Features.AiContext;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
public sealed class AiMembershipSnapshotStore(CompanyMembershipDbContext db) : IAiMembershipSnapshotSource
{
    public async Task<IReadOnlyList<AiMembershipSnapshot>> PageAsync(Guid tenantId, int page, int size, Func<BizConnect.CompanyMembership.Domain.Entities.Membership, BizConnect.CompanyMembership.Domain.Entities.Company, bool> isEligible, Func<Guid, BizConnect.CompanyMembership.Domain.Entities.Company, BizConnect.CompanyMembership.Domain.Entities.Membership, bool, IReadOnlyList<string>, AiMembershipSnapshot> project, CancellationToken ct)
    {
        // Bounded, consistent source snapshot. Commit before network I/O; never hold a DB transaction during AI calls.
        // The association's memberships are read in its own storage.
        using var association = TenantData.ForTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var memberships = await db.Memberships.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.MembershipId).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        var result = new List<AiMembershipSnapshot>();
        foreach (var member in memberships)
        {
            var company = await db.Companies.AsNoTracking().SingleAsync(x => x.CompanyId == member.CompanyId, ct);
            var eligible = isEligible(member, company);
            // Catalog edits advance linked Company versions alongside assignment/profile edits.
            var industries = eligible ? await (
                from link in db.CompanyIndustrys.AsNoTracking()join industry in db.Industries.AsNoTracking()on link.IndustryId equals industry.IndustryId
                where link.CompanyId == company.CompanyId && industry.Status == ActiveStatus.ACTIVE
                orderby industry.Code
                select industry.Code).Take(20).ToListAsync(ct) : [];
            result.Add(project(tenantId, company, member, eligible, industries));
        }

        await tx.CommitAsync(ct);
        return result;
    }
}
