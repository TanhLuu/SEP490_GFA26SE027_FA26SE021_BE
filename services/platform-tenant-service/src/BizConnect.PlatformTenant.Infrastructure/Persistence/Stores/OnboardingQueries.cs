using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
internal static class OnboardingQueries
{
    /// <summary>The setup facts of the associations still being set up, one query per table for the whole page.</summary>
    public static async Task<IReadOnlyDictionary<Guid, OnboardingFacts>> ReadAsync(PlatformTenantDbContext db, IEnumerable<(Guid TenantId, TenantStatus Status)> tenants, CancellationToken ct)
    {
        var rows = tenants.Where(t => t.Status is TenantStatus.PENDING or TenantStatus.PROVISIONING).ToArray();
        var pending = rows.Where(t => t.Status == TenantStatus.PENDING).Select(t => t.TenantId).ToArray();
        var provisioning = rows.Where(t => t.Status == TenantStatus.PROVISIONING).Select(t => t.TenantId).ToArray();
        var dossiers = pending.Length == 0 ? [] : await db.AssociationVerifications.AsNoTracking()
            .Where(x => pending.Contains(x.TenantId) && x.Status != AssociationVerificationStatus.DRAFT && x.Status != AssociationVerificationStatus.CANCELLED)
            .Select(x => new { x.TenantId, x.VerificationId, x.Status, x.DecisionReason, x.CreatedAt }).ToArrayAsync(ct);
        var unpaid = pending.Length == 0 ? [] : await db.TenantSubscriptions.AsNoTracking()
            .Where(x => pending.Contains(x.TenantId) && x.Operation == SubscriptionOperation.INITIAL && x.Status == TenantSubscriptionStatus.PENDING_PAYMENT)
            .Select(x => x.TenantId).ToArrayAsync(ct);
        var started = provisioning.Length == 0 ? [] : await db.TenantStatusHistory.AsNoTracking()
            .Where(x => provisioning.Contains(x.TenantId) && x.ToStatus == TenantStatus.PROVISIONING)
            .Select(x => new { x.TenantId, x.ChangedAt }).ToArrayAsync(ct);
        return rows.ToDictionary(t => t.TenantId, t =>
        {
            var own = dossiers.Where(x => x.TenantId == t.TenantId).ToArray();
            var latest = own.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.VerificationId).FirstOrDefault();
            return new OnboardingFacts(own.Any(x => x.Status == AssociationVerificationStatus.APPROVED), latest?.Status, latest?.DecisionReason, unpaid.Contains(t.TenantId),
                started.Where(x => x.TenantId == t.TenantId).Max(x => (DateTimeOffset?)x.ChangedAt));
        });
    }
}
