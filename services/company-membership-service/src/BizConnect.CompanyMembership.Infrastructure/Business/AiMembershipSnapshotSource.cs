using System.Data;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;
namespace BizConnect.CompanyMembership.Infrastructure.Business;

public sealed class AiMembershipSnapshotSource(CompanyMembershipDbContext db) : IAiMembershipSnapshotSource
{
    private static string Clip(string value, int size) => string.Concat(value.EnumerateRunes().Take(size).Select(x => x.ToString()));
    public async Task<IReadOnlyList<AiMembershipSnapshot>> PageAsync(Guid tenantId, int page, int size, CancellationToken ct)
    {
        Rules.Require(tenantId != Guid.Empty, 400, "AI_SYNC_INVALID_INPUT"); Rules.Page(page, size);
        // Bounded, consistent source snapshot. Commit before network I/O; never hold a DB transaction during AI calls.
        // The association's memberships are read in its own storage.
        using var association = TenantData.ForTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var memberships = await db.Memberships.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.MembershipId).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        var result = new List<AiMembershipSnapshot>();
        foreach (var member in memberships)
        {
            var company = await db.Companies.AsNoTracking().SingleAsync(x => x.CompanyId == member.CompanyId, ct);
            var eligible = member.Status == MembershipStatus.ACTIVE && (member.EndsAt is null || member.EndsAt > DateTimeOffset.UtcNow) && company.Status == CompanyStatus.ACTIVE;
            // Catalog edits advance linked Company versions alongside assignment/profile edits.
            var industries = eligible ? await (from link in db.CompanyIndustrys.AsNoTracking()
                join industry in db.Industries.AsNoTracking() on link.IndustryId equals industry.IndustryId
                where link.CompanyId == company.CompanyId && industry.Status == ActiveStatus.ACTIVE
                orderby industry.Code select industry.Code).Take(20).ToListAsync(ct) : [];
            result.Add(new(tenantId, company.CompanyId, member.MembershipId, company.Version, member.Version, eligible,
                eligible ? company.DisplayName : null, eligible ? company.Description : null,
                industries.Select(x => Clip(x, 160)).ToArray()));
        }
        await tx.CommitAsync(ct);
        return result;
    }
}
