using System.Data;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.Community.Queries;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.CompanyMembership.Infrastructure.Business;
public sealed class CommunityLookupReader(CompanyMembershipDbContext db) : ICommunityLookupReader
{
    private Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> Snapshot(CancellationToken ct) =>
        db.Database.BeginTransactionAsync(db.Database.IsNpgsql() ? IsolationLevel.RepeatableRead : IsolationLevel.Serializable, ct);
    public async Task<TargetValidationResult> ValidateAsync(Guid tenant, IReadOnlyList<TypedTarget> targets, CancellationToken ct)
    {
        if (tenant == Guid.Empty || targets is null || targets.Count is < 1 or > 100 ||
            targets.Any(x => x is null || x.Id == Guid.Empty || x.Type is not ("MEMBERSHIP_TIER" or "ORGANIZATION_UNIT" or "COMPANY")))
            throw new BusinessException(400, "INVALID_COMMUNITY_TARGETS");
        await using var tx = await Snapshot(ct);
        var ids = targets.Select(x => x.Id).Distinct().ToArray();
        var tiers = await db.MembershipTiers.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.TierId) && x.Status == ActiveStatus.ACTIVE).Select(x => x.TierId).ToArrayAsync(ct);
        var units = await db.OrganizationUnits.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.OrganizationUnitId) && x.Status == OrganizationUnitStatus.ACTIVE).Select(x => x.OrganizationUnitId).ToArrayAsync(ct);
        var companies = await db.Memberships.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.CompanyId) && x.Status == MembershipStatus.ACTIVE
            && db.Companies.Any(c => c.CompanyId == x.CompanyId && c.Status == CompanyStatus.ACTIVE)).Select(x => x.CompanyId).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(tenant, targets.Select(x => new TargetValidation(x.Type, x.Id, x.Type switch
        { "MEMBERSHIP_TIER" => tiers.Contains(x.Id), "ORGANIZATION_UNIT" => units.Contains(x.Id), _ => companies.Contains(x.Id) })).ToArray());
    }
    public async Task<MembershipContext> ContextAsync(Guid tenant, Guid company, CancellationToken ct)
    {
        await using var tx = await Snapshot(ct);
        var usable = await db.Companies.AsNoTracking().AnyAsync(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct);
        var member = await db.Memberships.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.CompanyId == company, ct);
        var active = usable && member?.Status == MembershipStatus.ACTIVE;
        var units = !active ? [] : await db.OrganizationUnitMemberships.AsNoTracking().Where(x => x.MembershipId == member!.MembershipId && x.Status == OrganizationUnitMembershipStatus.ACTIVE
            && db.OrganizationUnits.Any(u => u.OrganizationUnitId == x.OrganizationUnitId && u.TenantId == tenant && u.Status == OrganizationUnitStatus.ACTIVE))
            .OrderBy(x => x.OrganizationUnitId).Select(x => x.OrganizationUnitId).Take(1001).ToArrayAsync(ct);
        if (units.Length > 1000) throw new BusinessException(503, "COMMUNITY_LOOKUP_TOO_LARGE");
        await tx.CommitAsync(ct);
        // Preserve historical membership identity even when inactive: vote eligibility was frozen at OPEN.
        return new(tenant, company, usable, member?.MembershipId, active, active ? [member!.TierId] : [], units);
    }
    public async Task<EligibilityResult> EligibilityAsync(Guid tenant, EligibilityInput input, CancellationToken ct)
    {
        if (input is null || input.MembershipTierIds is null || input.OrganizationUnitIds is null ||
            input.MembershipTierIds.Count > 100 || input.OrganizationUnitIds.Count > 100 || input.MembershipTierIds.Contains(Guid.Empty) || input.OrganizationUnitIds.Contains(Guid.Empty))
            throw new BusinessException(400, "INVALID_COMMUNITY_CRITERIA");
        await using var tx = await Snapshot(ct);
        var tiers = input.MembershipTierIds.Distinct().ToArray(); var units = input.OrganizationUnitIds.Distinct().ToArray();
        var valid = await db.MembershipTiers.CountAsync(x => x.TenantId == tenant && tiers.Contains(x.TierId) && x.Status == ActiveStatus.ACTIVE, ct) == tiers.Length
            && await db.OrganizationUnits.CountAsync(x => x.TenantId == tenant && units.Contains(x.OrganizationUnitId) && x.Status == OrganizationUnitStatus.ACTIVE, ct) == units.Length;
        if (!valid) { await tx.CommitAsync(ct); return new(tenant, false, []); }
        var ids = await db.Memberships.AsNoTracking().Where(m => m.TenantId == tenant && m.Status == MembershipStatus.ACTIVE
            && db.Companies.Any(c => c.CompanyId == m.CompanyId && c.Status == CompanyStatus.ACTIVE)
            && (tiers.Length == 0 || tiers.Contains(m.TierId)) && (units.Length == 0 || db.OrganizationUnitMemberships.Any(u =>
                u.MembershipId == m.MembershipId && units.Contains(u.OrganizationUnitId) && u.Status == OrganizationUnitMembershipStatus.ACTIVE)))
            .OrderBy(x => x.MembershipId).Select(x => x.MembershipId).Take(10001).ToArrayAsync(ct);
        if (ids.Length > 10000) throw new BusinessException(503, "COMMUNITY_LOOKUP_TOO_LARGE");
        await tx.CommitAsync(ct); return new(tenant, true, ids);
    }
}
