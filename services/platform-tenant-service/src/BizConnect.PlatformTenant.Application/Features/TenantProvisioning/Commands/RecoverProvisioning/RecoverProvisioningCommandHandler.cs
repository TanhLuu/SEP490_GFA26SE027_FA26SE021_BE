using MediatR;
using Microsoft.Extensions.Logging;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.RecoverProvisioning;
public sealed class RecoverProvisioningCommandHandler(IProvisioningMaintenanceStore store, IntegrationEventsActions integrationEventsActions, TenantProvisioningActions tenantProvisioningActions, ProvisioningRetries retries, TimeProvider clock, ILogger<RecoverProvisioningCommandHandler> logger) : IRequestHandler<RecoverProvisioningCommand>
{
    public async Task Handle(RecoverProvisioningCommand r, CancellationToken ct)
    {
        await integrationEventsActions.PublishSubscriptionInvoiceRequestsAsync(ct);
        foreach (var id in retries.Next(await store.ReadyAsync(ct), clock.GetUtcNow()))
        {
            try
            {
                await tenantProvisioningActions.CompleteTenantProvisioningAsync(id, ct);
            }
            catch (Exception error) when (!ct.IsCancellationRequested)
            {
                // Every association paid on its own: a failure of one never stops the activation of the next.
                retries.Failed(id, clock.GetUtcNow());
                logger.LogWarning(error, "Association activation failed and is retried after {DelaySeconds} seconds. TenantId={TenantId}", (int)ProvisioningRetries.Delay.TotalSeconds, id);
            }
            finally
            {
                store.Clear();
            }
        }
    }
}
