using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Update;
public sealed class UpdateCommandHandler(MediatR.IMediator mediator, ITenantPaymentConfigurationStore storeTenantPaymentConfigurationStore, IBillingActor actor, TimeProvider clock) : IRequestHandler<UpdateCommand, TenantConfigurationView>
{
    public Task<TenantConfigurationView> Handle(UpdateCommand command, CancellationToken ct)
    {
        var tenantId = command.TenantId;
        var id = command.Id;
        var input = command.Input;
        actor.Association(tenantId);
        Metadata(input.DestinationReference, input.SecretReference, input.VerificationMethod);
        Require(!input.ClearSecretReference || input.SecretReference is null, 400, "CONFLICTING_SECRET_REFERENCE");
        return storeTenantPaymentConfigurationStore.InTenantTransactionAsync(tenantId, async () =>
        {
            var c = await mediator.Send(new BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.BillingConfigurationConfiguration.BillingConfigurationConfigurationQuery(tenantId, id), ct);
            c.DestinationReference = input.DestinationReference;
            c.VerificationMethod = input.VerificationMethod;
            if (input.ClearSecretReference)
                c.SecretReference = null;
            else if (input.SecretReference is not null)
                c.SecretReference = input.SecretReference;
            c.UpdatedAt = clock.GetUtcNow();
            await storeTenantPaymentConfigurationStore.SaveAsync(ct);
            return View(c);
        }, ct);
    }
}
