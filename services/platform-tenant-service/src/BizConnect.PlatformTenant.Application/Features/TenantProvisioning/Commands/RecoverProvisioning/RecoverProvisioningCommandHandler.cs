using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.RecoverProvisioning;
public sealed class RecoverProvisioningCommandHandler(IProvisioningMaintenanceStore store, IMediator mediator) : IRequestHandler<RecoverProvisioningCommand>
{
    public async Task Handle(RecoverProvisioningCommand r, CancellationToken ct)
    {
        await mediator.Send(new BizConnect.PlatformTenant.Application.Features.OutboxDelivery.Commands.PublishInvoiceOutbox.PublishInvoiceOutboxCommand(), ct);
        var ids = await store.ReadyAsync(ct);
        foreach (var id in ids)
        {
            await mediator.Send(new BizConnect.PlatformTenant.Application.Features.AdminTenants.Commands.CompleteProvisioning.CompleteProvisioningCommand(id), ct);
            store.Clear();
        }
    }
}
