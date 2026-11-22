using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.TenantAvailability;
using BizConnect.PlatformTenant.Domain.Entities;

using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class TenantAvailabilityStore(PlatformTenantDbContext db) : ITenantAvailabilityStore
{
    public Task<Tenant?> TenantAsync(Guid tenantId, CancellationToken ct) => db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);
    public Task<TenantStatusHistory?> LastChangeAsync(Guid tenantId, TenantStatus status, CancellationToken ct) => db.TenantStatusHistory.AsNoTracking().Where(x => x.TenantId == tenantId && x.ToStatus == status).OrderByDescending(x => x.ChangedAt).ThenByDescending(x => x.HistoryId).FirstOrDefaultAsync(ct);
    public Task<bool> LegalApprovedAsync(Guid tenantId, CancellationToken ct) => AssociationLegalQueries.ApprovedAsync(db, tenantId, ct);
}
