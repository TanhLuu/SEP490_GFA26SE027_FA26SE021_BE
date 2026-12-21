using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.UnitTests.Common;

public sealed class FakeMaintenance(FakeCompanyStore store) : IMembershipMaintenanceStore
{
    public List<(string Operation, object? Argument)> Calls { get; } = [];
    public Exception? Failure { get; set; }
    public Task<MembershipTermCandidate[]> ScheduledAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult((from t in store.Rows<MembershipPackageSubscription>() join m in store.Rows<Membership>() on t.MembershipId equals m.MembershipId where t.Status == PackageSubscriptionStatus.PAID && t.ReplacedAt == null && t.StartsAt <= now && t.EndsAt > now && t.BillingInvoiceId != null && m.Status == MembershipStatus.ACTIVE && m.BillingInvoiceId != t.BillingInvoiceId orderby t.StartsAt descending select new MembershipTermCandidate(m.MembershipId, m.TenantId)).Take(100).ToArray());
    public Task<MembershipTermCandidate[]> ExpiredAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult(store.Rows<Membership>().Where(m => m.Status == MembershipStatus.ACTIVE && m.EndsAt <= now).OrderBy(m => m.EndsAt).Take(100).Select(m => new MembershipTermCandidate(m.MembershipId, m.TenantId)).ToArray());
    public Task<Guid[]> PendingPaymentsAsync(int offset, CancellationToken ct) { Calls.Add(("pending", offset)); return Task.FromResult(store.Rows<MembershipPackageSubscription>().Where(t => t.Status == PackageSubscriptionStatus.PENDING && t.BillingInvoiceId != null).OrderBy(t => t.CreatedAt).ThenBy(t => t.SubscriptionId).Skip(offset).Take(50).Select(t => t.SubscriptionId).ToArray()); }
    public Task<Guid[]> OverduePurchasesAsync(DateTimeOffset now, Guid[] skip, CancellationToken ct) { Calls.Add(("overdue", skip)); return Task.FromResult(store.Rows<MembershipPackageSubscription>().Where(t => t.Status == PackageSubscriptionStatus.PENDING && t.DueAt <= now && !skip.Contains(t.SubscriptionId)).OrderBy(t => t.DueAt).Take(50).Select(t => t.SubscriptionId).ToArray()); }
    public Task<Guid[]> AiTenantsAsync(Guid? after, CancellationToken ct) { Calls.Add(("ai", after)); return Task.FromResult(store.Rows<Membership>().Select(m => m.TenantId).Distinct().Where(t => after == null || StringComparer.Ordinal.Compare(t.ToString("D"), after.Value.ToString("D")) > 0).OrderBy(t => t.ToString("D"), StringComparer.Ordinal).Take(50).ToArray()); }
}
