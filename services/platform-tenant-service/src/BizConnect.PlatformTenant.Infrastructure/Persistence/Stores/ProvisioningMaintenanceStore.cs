using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class ProvisioningMaintenanceStore(PlatformTenantDbContext db) : IProvisioningMaintenanceStore
{
    public Task<Guid[]> ReadyAsync(CancellationToken ct) => db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.PROVISIONING && db.OutboxMessages.Any(m => m.AggregateId == t.TenantId && m.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested && m.Status == OutboxMessageStatus.PUBLISHED)).OrderBy(t => t.TenantId).Select(t => t.TenantId).Take(20).ToArrayAsync(ct);
    public void Clear() => db.ChangeTracker.Clear();
}
