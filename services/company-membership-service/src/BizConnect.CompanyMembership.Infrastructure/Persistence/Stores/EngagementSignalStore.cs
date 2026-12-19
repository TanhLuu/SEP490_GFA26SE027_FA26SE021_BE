using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Data;
using BizConnect.CompanyMembership.Application.Features.Insights;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;

using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementSignals;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
// Membership standing informs renewal and eligibility, never activity points.
// Association data: read in the association's scope (its schema when storage is isolated).
public sealed class EngagementSignalStore(CompanyMembershipDbContext db, TenantFanOut? associations = null) : IEngagementSignalReader, IEngagementMemberReader
{
    public async Task<T> ReadAsync<T>(ReadEngagementSignalsQuery r, Func<MembershipPackageSubscription[], Guid[]> versionIdsFor, Func<EngagementSignalSnapshot, T> select, CancellationToken ct)
    {
        using var association = TenantData.ForTenant(r.Tenant);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var captured = await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
        var member = await db.Memberships.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == r.Tenant && x.CompanyId == r.Company, ct);
        var memberId = member?.MembershipId;
        var terms = await db.MembershipPackageSubscriptions.AsNoTracking().Where(x => x.MembershipId == memberId && x.Status == PackageSubscriptionStatus.PAID).ToArrayAsync(ct);
        var versionIds = versionIdsFor(terms);
        var versions = await db.MembershipPackageVersions.AsNoTracking().Where(x => versionIds.Contains(x.PackageVersionId)).ToDictionaryAsync(x => x.PackageVersionId, ct);
        var result = select(new(captured, memberId, terms, versions, member?.ActivatedAt ?? member?.CreatedAt));
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<EngagementMemberPage> ActiveAsync(Guid? tenant, Guid? after, int size, CancellationToken ct)
    {
        if (tenant is { } one)
        {
            using (TenantData.ForTenant(one))
                return await PageAsync(tenant, after, size, ct);
        }

        if (associations is null)
            return await PageAsync(null, after, size, ct);
        // Every association: each schema's next page by membership id, merged in the same (uuid = canonical text) order.
        // A row a schema did not return follows `size` rows of that schema, so it can never be in this merged page.
        var pages = await associations.CollectAsync(async token => new[] { await PageAsync(null, after, size, token) }.AsEnumerable(), ct);
        var rows = pages.SelectMany(p => p.Items).OrderBy(x => x.MembershipId.ToString("D"), StringComparer.Ordinal).ToList();
        var more = rows.Count > size || pages.Any(p => p.Next is not null);
        return new(rows.Take(size).ToArray(), more && rows.Count > 0 ? rows[Math.Min(size, rows.Count) - 1].MembershipId : null);
    }

    private async Task<EngagementMemberPage> PageAsync(Guid? tenant, Guid? after, int size, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var rows = await db.Memberships.AsNoTracking()
            .Where(EngagementMembershipFacts.AssessmentCandidate)
            .Where(m => (tenant == null || m.TenantId == tenant) && (after == null || m.MembershipId.CompareTo(after.Value) > 0))
            .Where(m => db.MembershipPackageSubscriptions.Any(term => term.MembershipId == m.MembershipId &&
                term.Status == PackageSubscriptionStatus.PAID && term.StartsAt <= now && term.EndsAt != null))
            .OrderBy(m => m.MembershipId)
            .Take(size + 1)
            .Select(m => new EngagementMember(m.TenantId, m.CompanyId, m.MembershipId,
                tenant == null ? null : db.Companies.Where(company => company.CompanyId == m.CompanyId)
                    .Select(company => string.IsNullOrWhiteSpace(company.DisplayName) ? company.LegalName : company.DisplayName)
                    .FirstOrDefault()))
            .ToListAsync(ct);
        return new(rows.Take(size).ToArray(), rows.Count > size ? rows[size - 1].MembershipId : null);
    }
}
