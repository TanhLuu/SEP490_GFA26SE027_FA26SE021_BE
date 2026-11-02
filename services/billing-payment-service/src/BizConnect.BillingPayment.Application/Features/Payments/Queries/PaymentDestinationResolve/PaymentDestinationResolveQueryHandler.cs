using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationResolve;
public sealed class PaymentDestinationResolveQueryHandler(MediatR.IMediator mediator, IPaymentConfigurationStore storePaymentConfigurationStore, IPayOsRuntime payOsRuntime, IMerchantCredentialSource merchants) : IRequestHandler<PaymentDestinationResolveQuery, PayOsDestination>
{
    public async Task<PayOsDestination> Handle(PaymentDestinationResolveQuery command, CancellationToken ct)
    {
        var intent = command.intent;
        if (intent.MerchantCredentialId is not null)
            return await payOsRuntime.DestinationAsync(intent.DestinationReferenceSnapshot!, await StoredReference(intent, PaymentProvider.PAYOS, ct), ct);
        var config = await SnapshotConfiguration(intent, ct);
        if (config is null)
        {
            var platform = await payOsRuntime.LegacyPlatformAsync(ct);
            BillingActor.Require(platform.ClientId == intent.DestinationReferenceSnapshot, 422, "PAYMENT_DESTINATION_CHANGED");
            return platform;
        }

        return await payOsRuntime.DestinationAsync(intent.DestinationReferenceSnapshot!, config.SecretReference!, ct);
    }

    /// <summary>The tenant configuration snapshot of an intent; null for platform-subscription payments.</summary>
    private async Task<TenantPaymentConfiguration?> SnapshotConfiguration(PaymentIntent intent, CancellationToken ct)
    {
        if (intent.TenantPaymentConfigurationId is null)
            return null;
        var config = await storePaymentConfigurationStore.ConfigurationAsync(intent.TenantPaymentConfigurationId.Value, ct);
        BillingActor.Require(config is not null && config.DestinationReference == intent.DestinationReferenceSnapshot && !string.IsNullOrWhiteSpace(config.SecretReference), 422, "PAYMENT_DESTINATION_UNAVAILABLE");
        if (config!.SecretReference!.StartsWith(MerchantReferences.Prefix, StringComparison.Ordinal))
        {
            var id = MerchantReferences.Parse(config.SecretReference) ?? throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
            var c = await merchants.FindAsync(id, ct);
            BillingActor.Require(c is not null && c.ScopeId == config.TenantId, 422, "PAYMENT_DESTINATION_UNAVAILABLE");
            MerchantReferences.Bind(c!, await mediator.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationProvider.PaymentDestinationProviderQuery(intent), ct), intent.DestinationReferenceSnapshot!, config.TenantPaymentConfigurationId);
        }

        return config;
    }

    private async Task<string> StoredReference(PaymentIntent intent, PaymentProvider provider, CancellationToken ct)
    {
        var c = await merchants.FindAsync(intent.MerchantCredentialId!.Value, ct);
        BillingActor.Require(c is not null, 422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        MerchantReferences.Bind(c!, provider, intent.DestinationReferenceSnapshot!, intent.TenantPaymentConfigurationId);
        return MerchantReferences.Of(c!.MerchantCredentialId);
    }
}
