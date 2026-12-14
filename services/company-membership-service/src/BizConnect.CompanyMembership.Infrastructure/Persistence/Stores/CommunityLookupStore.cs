using System.Data;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

using BizConnect.CompanyMembership.Application.Features.Community;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
public sealed class CommunityLookupStore(CompanyMembershipDbContext db) : ICommunityLookupReader
{
    private Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> Snapshot(CancellationToken ct) => db.Database.BeginTransactionAsync(db.Database.IsNpgsql() ? IsolationLevel.RepeatableRead : IsolationLevel.Serializable, ct);
    public async Task<TargetValidationResult> ValidateAsync(Guid tenant, IReadOnlyList<TypedTarget> targets, CancellationToken ct)
    {
        await using var tx = await Snapshot(ct);
        var ids = targets.Select(x => x.Id).Distinct().ToArray();
        var packages = await db.MembershipPackages.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.PackageId)).Select(x => x.PackageId).ToArrayAsync(ct);
        var companies = await db.Memberships.AsNoTracking().Where(x => x.TenantId == tenant && ids.Contains(x.CompanyId) && x.Status == MembershipStatus.ACTIVE && (x.EndsAt == null || x.EndsAt > DateTimeOffset.UtcNow) && db.Companies.Any(c => c.CompanyId == x.CompanyId && c.Status == CompanyStatus.ACTIVE)).Select(x => x.CompanyId).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(tenant, targets.Select(x => new TargetValidation(x.Type, x.Id, x.Type switch
        {
            "MEMBERSHIP_PACKAGE" => packages.Contains(x.Id),
            _ => companies.Contains(x.Id)})).ToArray());
    }

    public async Task<T> ContextAsync<T>(Guid tenant, Guid company, Func<bool, BizConnect.CompanyMembership.Domain.Entities.Membership?, T> project, CancellationToken ct)
    {
        await using var tx = await Snapshot(ct);
        var usable = await db.Companies.AsNoTracking().AnyAsync(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct);
        var member = await db.Memberships.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.CompanyId == company, ct);
        var result = project(usable, member);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<T> EligibilityAsync<T>(Guid tenant, Func<Guid[], T> select, CancellationToken ct)
    {
        await using var tx = await Snapshot(ct);
        var ids = await db.Memberships.AsNoTracking().Where(m => m.TenantId == tenant && m.Status == MembershipStatus.ACTIVE && (m.EndsAt == null || m.EndsAt > DateTimeOffset.UtcNow) && db.Companies.Any(c => c.CompanyId == m.CompanyId && c.Status == CompanyStatus.ACTIVE)).OrderBy(x => x.MembershipId).Select(x => x.MembershipId).Take(10001).ToArrayAsync(ct);
        var result = select(ids);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<IReadOnlyList<Guid>> ActiveMemberCompaniesAsync(Guid tenant, Guid? after, int skip, int take, CancellationToken ct, IReadOnlyList<Guid>? packageIds = null,
        int? expiringWithinDays = null)
    {
        var now = DateTimeOffset.UtcNow;
        var packages = packageIds?.Distinct().ToArray() ?? [];
        DateTimeOffset? endsBy = expiringWithinDays is { } days ? now.AddDays(days) : null;
        return await db.Memberships.AsNoTracking().Where(m => m.TenantId == tenant && (after == null || m.CompanyId.CompareTo(after.Value) > 0) && m.Status == MembershipStatus.ACTIVE && (m.EndsAt == null || m.EndsAt > now) && (packages.Length == 0 || m.PackageId != null && packages.Contains(m.PackageId.Value)) && (endsBy == null || m.EndsAt != null && m.EndsAt <= endsBy) && db.Companies.Any(c => c.CompanyId == m.CompanyId && c.Status == CompanyStatus.ACTIVE)).OrderBy(m => m.CompanyId).Select(m => m.CompanyId).Skip(skip).Take(take).ToArrayAsync(ct);
    }
}
