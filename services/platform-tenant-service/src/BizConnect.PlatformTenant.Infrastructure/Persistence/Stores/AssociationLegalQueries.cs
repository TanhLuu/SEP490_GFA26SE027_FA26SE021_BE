using Microsoft.EntityFrameworkCore;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public static class AssociationLegalQueries
{
    public static Task<bool> ApprovedAsync(PlatformTenantDbContext db, Guid tenantId, CancellationToken ct) => db.AssociationVerifications.AnyAsync(x => x.TenantId == tenantId && x.Status == APPROVED, ct);
    public static async Task<DateTimeOffset?> VerifiedAtAsync(PlatformTenantDbContext db, Guid tenantId, CancellationToken ct) => await db.AssociationVerifications.Where(x => x.TenantId == tenantId && x.Status == APPROVED).MaxAsync(x => (DateTimeOffset? )x.DecidedAt, ct);
}
