using System.Data;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

public sealed class AiMembershipSnapshotSource(CompanyMembershipDbContext db) : IAiMembershipSnapshotSource
{
    private static string Clip(string value, int size) => string.Concat(value.EnumerateRunes().Take(size).Select(x => x.ToString()));
    public async Task<IReadOnlyList<AiMembershipSnapshot>> PageAsync(Guid tenantId, int page, int size, CancellationToken ct)
    {
        Rules.Require(tenantId != Guid.Empty, 400, "AI_SYNC_INVALID_INPUT"); Rules.Page(page, size);
        // Bounded, consistent source snapshot. Commit before network I/O; never hold a DB transaction during AI calls.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var memberships = await db.Memberships.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.MembershipId).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        var result = new List<AiMembershipSnapshot>();
        foreach (var member in memberships)
        {
            var company = await db.Companies.AsNoTracking().SingleAsync(x => x.CompanyId == member.CompanyId, ct);
            var eligible = member.Status == MembershipStatus.ACTIVE && (member.EndsAt is null || member.EndsAt > DateTimeOffset.UtcNow) && company.Status == CompanyStatus.ACTIVE;
            var publicProfile = eligible && await db.CompanyVisibilityPolicies.AsNoTracking().AnyAsync(x =>
                x.CompanyId == company.CompanyId && x.ResourceType == VisibilityResourceType.PROFILE && x.VisibilityLevel == VisibilityLevel.PUBLIC, ct);
            // Industry catalog is read-only in current APIs. Company.Version covers assignment/profile/visibility edits.
            // An out-of-band catalog edit at unchanged versions is deliberately rejected as a version conflict by AI.
            var industries = publicProfile ? await (from link in db.CompanyIndustrys.AsNoTracking()
                join industry in db.Industries.AsNoTracking() on link.IndustryId equals industry.IndustryId
                where link.CompanyId == company.CompanyId && industry.Status == ActiveStatus.ACTIVE
                orderby industry.Code select industry.Code).Take(20).ToListAsync(ct) : [];
            var capabilities = publicProfile ? await db.CompanyCapabilities.AsNoTracking().Where(x => x.CompanyId == company.CompanyId &&
                x.VisibilityLevel == VisibilityLevel.PUBLIC && x.Status == ProfileItemStatus.ACTIVE).OrderBy(x => x.Name).ThenBy(x => x.CapabilityId)
                .Select(x => x.Name).Take(20).ToListAsync(ct) : [];
            var products = publicProfile ? await db.ProductServices.AsNoTracking().Where(x => x.CompanyId == company.CompanyId &&
                x.VisibilityLevel == VisibilityLevel.PUBLIC && x.Status == ProfileItemStatus.ACTIVE).OrderBy(x => x.Name).ThenBy(x => x.ProductServiceId)
                .Select(x => x.Name).Take(20).ToListAsync(ct) : [];
            result.Add(new(tenantId, company.CompanyId, member.MembershipId, company.Version, member.Version, eligible,
                publicProfile ? company.DisplayName : null, publicProfile ? company.Description : null,
                industries.Select(x => Clip(x, 160)).ToArray(), capabilities.Select(x => Clip(x, 160)).ToArray(), products.Select(x => Clip(x, 160)).ToArray()));
        }
        await tx.CommitAsync(ct);
        return result;
    }
}
