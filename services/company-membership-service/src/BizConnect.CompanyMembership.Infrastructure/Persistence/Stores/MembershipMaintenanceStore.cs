using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
public sealed class MembershipMaintenanceStore(CompanyMembershipDbContext db) : IMembershipMaintenanceStore
{
    public Task<MembershipTermCandidate[]> ScheduledAsync(DateTimeOffset now, CancellationToken ct) => db.MembershipPackageSubscriptions.AsNoTracking().Where(term => term.Status == PackageSubscriptionStatus.PAID && term.ReplacedAt == null && term.StartsAt <= now && term.EndsAt > now && term.BillingInvoiceId != null).Join(db.Memberships.Where(member => member.Status == MembershipStatus.ACTIVE), term => term.MembershipId, member => member.MembershipId, (term, member) => new { term, member }).Where(x => x.member.BillingInvoiceId != x.term.BillingInvoiceId).OrderByDescending(x => x.term.StartsAt).Take(100).Select(x => new MembershipTermCandidate(x.member.MembershipId, x.member.TenantId)).ToArrayAsync(ct);
    public Task<MembershipTermCandidate[]> ExpiredAsync(DateTimeOffset now, CancellationToken ct) => db.Memberships.AsNoTracking().Where(x => x.Status == MembershipStatus.ACTIVE && x.EndsAt != null && x.EndsAt <= now).OrderBy(x => x.EndsAt).Take(100).Select(x => new MembershipTermCandidate(x.MembershipId, x.TenantId)).ToArrayAsync(ct);
    public Task<Guid[]> PendingPaymentsAsync(int offset, CancellationToken ct) => db.MembershipPackageSubscriptions.AsNoTracking().Where(x => x.Status == PackageSubscriptionStatus.PENDING && x.BillingInvoiceId != null).OrderBy(x => x.CreatedAt).ThenBy(x => x.SubscriptionId).Skip(offset).Take(50).Select(x => x.SubscriptionId).ToArrayAsync(ct);
    public Task<Guid[]> OverduePurchasesAsync(DateTimeOffset now, Guid[] skip, CancellationToken ct) => db.MembershipPackageSubscriptions.AsNoTracking().Where(x => x.Status == PackageSubscriptionStatus.PENDING && x.DueAt <= now && !skip.Contains(x.SubscriptionId)).OrderBy(x => x.DueAt).Take(50).Select(x => x.SubscriptionId).ToArrayAsync(ct);
    public Task<Guid[]> AiTenantsAsync(Guid? after, CancellationToken ct) => db.Memberships.AsNoTracking().Select(x => x.TenantId).Distinct().Where(x => after == null || x.CompareTo(after.Value) > 0).OrderBy(x => x).Take(50).ToArrayAsync(ct);
}
