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
            targets.Any(x => x is null || x.Id == Guid.Empty || x.Type is not ("MEMBERSHIP_PACKAGE" or "COMPANY")))
            throw new BusinessException(400, "INVALID_COMMUNITY_TARGETS");
        await using var tx = await Snapshot(ct);
        var ids = targets.Select(x => x.Id).Distinct().ToArray();
        var packages = await db.MembershipPackages.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.PackageId)).Select(x => x.PackageId).ToArrayAsync(ct);
        var companies = await db.Memberships.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.CompanyId) && x.Status == MembershipStatus.ACTIVE && (x.EndsAt == null || x.EndsAt > DateTimeOffset.UtcNow)
            && db.Companies.Any(c => c.CompanyId == x.CompanyId && c.Status == CompanyStatus.ACTIVE)).Select(x => x.CompanyId).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(tenant, targets.Select(x => new TargetValidation(x.Type, x.Id, x.Type switch
        { "MEMBERSHIP_PACKAGE" => packages.Contains(x.Id), _ => companies.Contains(x.Id) })).ToArray());
    }
    public async Task<MembershipContext> ContextAsync(Guid tenant, Guid company, CancellationToken ct)
    {
        await using var tx = await Snapshot(ct);
        var usable = await db.Companies.AsNoTracking().AnyAsync(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct);
        var member = await db.Memberships.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.CompanyId == company, ct);
        var active = usable && member?.Status == MembershipStatus.ACTIVE && (member.EndsAt is null || member.EndsAt > DateTimeOffset.UtcNow);
        await tx.CommitAsync(ct);
        // Preserve historical membership identity even when inactive: vote eligibility was frozen at OPEN.
        return new(tenant, company, usable, member?.MembershipId, active, active && member!.PackageId is { } packageId ? [packageId] : []);
    }
    public async Task<EligibilityResult> EligibilityAsync(Guid tenant, EligibilityInput input, CancellationToken ct)
    {
        if (input is null || input.MembershipPackageIds is null ||
            input.MembershipPackageIds.Count > 100 || input.MembershipPackageIds.Contains(Guid.Empty))
            throw new BusinessException(400, "INVALID_COMMUNITY_CRITERIA");
        await using var tx = await Snapshot(ct);
        var packages = input.MembershipPackageIds.Distinct().ToArray();
        var valid = await db.MembershipPackages.CountAsync(x => x.TenantId == tenant && packages.Contains(x.PackageId), ct) == packages.Length;
        if (!valid) { await tx.CommitAsync(ct); return new(tenant, false, []); }
        var ids = await db.Memberships.AsNoTracking().Where(m => m.TenantId == tenant && m.Status == MembershipStatus.ACTIVE && (m.EndsAt == null || m.EndsAt > DateTimeOffset.UtcNow)
            && db.Companies.Any(c => c.CompanyId == m.CompanyId && c.Status == CompanyStatus.ACTIVE)
            && (packages.Length == 0 || m.PackageId != null && packages.Contains(m.PackageId.Value)))
            .OrderBy(x => x.MembershipId).Select(x => x.MembershipId).Take(10001).ToArrayAsync(ct);
        if (ids.Length > 10000) throw new BusinessException(503, "COMMUNITY_LOOKUP_TOO_LARGE");
        await tx.CommitAsync(ct); return new(tenant, true, ids);
    }
    public async Task<IReadOnlyList<Guid>> ActiveMemberCompaniesAsync(Guid tenant, int skip, int take, CancellationToken ct)
    {
        if (tenant == Guid.Empty) throw new BusinessException(400, "INVALID_COMMUNITY_TARGETS");
        var now = DateTimeOffset.UtcNow;
        return await db.Memberships.AsNoTracking()
            .Where(m => m.TenantId == tenant && m.Status == MembershipStatus.ACTIVE && (m.EndsAt == null || m.EndsAt > now)
                && db.Companies.Any(c => c.CompanyId == m.CompanyId && c.Status == CompanyStatus.ACTIVE))
            .OrderBy(m => m.CompanyId).Select(m => m.CompanyId)
            .Skip(skip).Take(take).ToArrayAsync(ct);
    }
}
