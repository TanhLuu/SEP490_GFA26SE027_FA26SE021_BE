using Microsoft.EntityFrameworkCore;

using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public static class AssociationLegalQueries
{
    public static Task<bool> ApprovedAsync(PlatformTenantDbContext db, Guid tenantId, CancellationToken ct) => db.AssociationVerifications.AnyAsync(x => x.TenantId == tenantId && x.Status == APPROVED, ct);
    /// <summary>Optional documents an association added on its own: the dossier was opened by the account that administers the
    /// association (the actor of its first history line). A request the platform raised by itself has no actor there, and
    /// one a Super Admin opened has theirs. An administrator account is handed over with the same identifier.</summary>
    public static IQueryable<AssociationVerification> SelfSubmitted(PlatformTenantDbContext db) => db.AssociationVerifications.AsNoTracking().Where(v => v.Kind == AssociationVerificationKind.REVERIFICATION && v.Severity == AssociationVerificationSeverity.NOTICE
        && db.AssociationVerificationHistory.Any(h => h.VerificationId == v.VerificationId && h.FromStatus == null && h.ChangedByAccountId != null
            && db.AssociationRegistrations.Any(r => r.ApprovedTenantId == v.TenantId && r.SubmittedByAccountId == h.ChangedByAccountId)));

    /// <summary>Approved dossiers that verify the association; documents it added on its own do not move the date.</summary>
    public static IQueryable<AssociationVerification> Verifying(PlatformTenantDbContext db)
    {
        var self = SelfSubmitted(db);
        return db.AssociationVerifications.AsNoTracking().Where(x => x.Status == APPROVED && !self.Any(s => s.VerificationId == x.VerificationId));
    }

    public static async Task<DateTimeOffset?> VerifiedAtAsync(PlatformTenantDbContext db, Guid tenantId, CancellationToken ct) => await Verifying(db).Where(x => x.TenantId == tenantId).MaxAsync(x => (DateTimeOffset? )x.DecidedAt, ct);
}
