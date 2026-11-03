using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.Payments;

/// <summary>Where a payment intent's money goes: its provider, the PayOS merchant it was bound to, and binding a new intent to one.</summary>
public sealed class PaymentDestinationActions(IPaymentConfigurationStore store, IPayOsRuntime payOsRuntime, IMerchantCredentialSource merchants)
{
    public async Task<PaymentProvider> ProviderAsync(PaymentIntent intent, CancellationToken ct) =>
        (await store.ChannelByIdAsync(intent.PaymentChannelId, ct))?.ProviderCode ?? throw new BillingException(422, "PAYMENT_CHANNEL_UNAVAILABLE");

    public async Task<PayOsDestination> ResolveAsync(PaymentIntent intent, CancellationToken ct)
    {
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

    public async Task BindSnapshotAsync(PaymentIntent intent, string reference, TenantPaymentConfiguration? config, Guid? payee, PaymentProvider provider, CancellationToken ct)
    {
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
    }

    /// <summary>The tenant configuration snapshot of an intent; null for platform-subscription payments.</summary>
    private async Task<TenantPaymentConfiguration?> SnapshotConfiguration(PaymentIntent intent, CancellationToken ct)
    {
        if (intent.TenantPaymentConfigurationId is null)
            return null;
        var config = await store.ConfigurationAsync(intent.TenantPaymentConfigurationId.Value, ct);
        BillingActor.Require(config is not null && config.DestinationReference == intent.DestinationReferenceSnapshot && !string.IsNullOrWhiteSpace(config.SecretReference), 422, "PAYMENT_DESTINATION_UNAVAILABLE");
        if (config!.SecretReference!.StartsWith(MerchantReferences.Prefix, StringComparison.Ordinal))
        {
            var id = MerchantReferences.Parse(config.SecretReference) ?? throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
            var c = await merchants.FindAsync(id, ct);
            BillingActor.Require(c is not null && c.ScopeId == config.TenantId, 422, "PAYMENT_DESTINATION_UNAVAILABLE");
            MerchantReferences.Bind(c!, await ProviderAsync(intent, ct), intent.DestinationReferenceSnapshot!, config.TenantPaymentConfigurationId);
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
