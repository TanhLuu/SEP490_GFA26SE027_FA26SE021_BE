using MediatR;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.RecoverProvisioning;
public sealed class RecoverProvisioningCommandHandler(IProvisioningMaintenanceStore store, IntegrationEventsActions integrationEventsActions, TenantProvisioningActions tenantProvisioningActions) : IRequestHandler<RecoverProvisioningCommand>
{
    public async Task Handle(RecoverProvisioningCommand r, CancellationToken ct)
    {
        await integrationEventsActions.PublishSubscriptionInvoiceRequestsAsync(ct);
        var ids = await store.ReadyAsync(ct);
        foreach (var id in ids)
        {
            await tenantProvisioningActions.CompleteTenantProvisioningAsync(id, ct);
            store.Clear();
        }
    }
}
