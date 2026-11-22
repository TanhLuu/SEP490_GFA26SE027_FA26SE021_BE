using BizConnect.CompanyMembership.Application.Features.Insights;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;
using System.Data;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;

public sealed class EngagementRenewalStore(CompanyMembershipDbContext db) : IEngagementRenewalReader
{
    public async Task<EngagementRenewalSnapshot> ReadAsync(Guid tenant, DateTimeOffset since, DateTimeOffset asOf, Guid? after, int size, CancellationToken ct)
    {
        using var scope = TenantData.ForTenant(tenant);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var mature = asOf.AddDays(-30);
        var candidates = await (from term in db.MembershipPackageSubscriptions.AsNoTracking()
            join member in db.Memberships.AsNoTracking() on term.MembershipId equals member.MembershipId
            where member.TenantId == tenant && term.Status == PackageSubscriptionStatus.PAID && term.ReplacedAt == null
                && term.StartsAt != null && term.EndsAt != null && term.StartsAt < term.EndsAt
                && term.EndsAt >= since && term.EndsAt <= mature && term.CreatedAt <= asOf
                && (after == null || term.SubscriptionId.CompareTo(after.Value) > 0)
            orderby term.SubscriptionId
            select new { Term = term, member.CompanyId }).Take(size + 1).ToArrayAsync(ct);
        var page = candidates.Take(size).ToArray();
        var members = page.Select(x => x.Term.MembershipId).Distinct().ToArray();
        var paid = await db.MembershipPackageSubscriptions.AsNoTracking().Where(x => members.Contains(x.MembershipId)
            && x.Status == PackageSubscriptionStatus.PAID && x.StartsAt != null && x.EndsAt != null && x.StartsAt < x.EndsAt
            && x.CreatedAt <= asOf).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(page.Select(x => (x.Term, x.CompanyId)).ToArray(), paid,
            candidates.Length > size ? page[^1].Term.SubscriptionId : null);
    }
}
