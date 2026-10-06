using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed class PlatformIntegrationWorker(IServiceScopeFactory scopes, IConfiguration configuration,
    ILogger<PlatformIntegrationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!configuration.GetValue("PlatformIntegration:Enabled", false)) return;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<InvoiceOutboxDispatcher>().DispatchDueAsync(ct);
                var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
                var ids = await db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.PROVISIONING
                    && db.OutboxMessages.Any(m => m.AggregateId == t.TenantId && m.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested
                        && m.Status == OutboxMessageStatus.PUBLISHED)).OrderBy(t => t.TenantId).Select(t => t.TenantId).Take(20).ToArrayAsync(ct);
                foreach (var id in ids)
                {
                    await scope.ServiceProvider.GetRequiredService<BizConnect.PlatformTenant.Application.Integration.ITenantProvisioningService>().CompleteAsync(id, ct);
                    db.ChangeTracker.Clear();
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("Platform integration deferred; persisted sources remain recoverable."); }
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
        }
    }
}
