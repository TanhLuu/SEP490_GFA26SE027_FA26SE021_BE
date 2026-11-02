using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentDestinationBindSnapshot;
public sealed class PaymentDestinationBindSnapshotCommandHandler(IMerchantCredentialSource merchants) : IRequestHandler<PaymentDestinationBindSnapshotCommand, MediatR.Unit>
{
    public async Task<MediatR.Unit> Handle(PaymentDestinationBindSnapshotCommand command, CancellationToken ct)
    {
        var intent = command.intent;
        var reference = command.reference;
        var config = command.config;
        var payee = command.payee;
        var provider = command.provider;
        if (reference.StartsWith(MerchantReferences.Prefix, StringComparison.Ordinal))
        {
            var credentialId = MerchantReferences.Parse(reference) ?? throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
            var credential = await merchants.FindAsync(credentialId, ct);
            BillingActor.Require(credential is not null, 422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
            MerchantReferences.Bind(credential!, provider, intent.DestinationReferenceSnapshot!, config?.TenantPaymentConfigurationId);
            BillingActor.Require(config is null || credential!.ScopeId == payee, 422, "PAYMENT_DESTINATION_UNAVAILABLE");
            intent.MerchantCredentialId = credentialId;
        }
        else if (config is not null)
            await merchants.AuthorizeLegacyTenantAsync(reference, provider, payee!.Value, ct);
        return MediatR.Unit.Value;
    }
}
