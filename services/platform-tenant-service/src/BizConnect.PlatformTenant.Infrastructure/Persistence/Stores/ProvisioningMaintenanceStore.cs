using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class ProvisioningMaintenanceStore(PlatformTenantDbContext db) : IProvisioningMaintenanceStore
{
    /// <summary>Every one of them: an association is here for seconds, and the caller decides who goes first.</summary>
    public Task<Guid[]> ReadyAsync(CancellationToken ct) => db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.PROVISIONING && db.OutboxMessages.Any(m => m.AggregateId == t.TenantId && m.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested && m.Status == OutboxMessageStatus.PUBLISHED)).OrderBy(t => t.TenantId).Select(t => t.TenantId).ToArrayAsync(ct);
    public void Clear() => db.ChangeTracker.Clear();
}
