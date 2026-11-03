using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Infrastructure.External;
// Local validation/decryption only. Enabling a channel never sends a payment request.
public sealed class MerchantReadiness(IPayOsRuntime payOsRuntime, IPayOsSecretResolver payOsSecrets, IMerchantCredentialSource source) : IMerchantReadiness
{
    public async Task PlatformAsync(PaymentProvider provider, CancellationToken ct)
    {
        var destination = await payOsRuntime.PlatformAsync(ct);
        var keys = await payOsSecrets.ResolveAsync(destination.SecretReference, ct);
        BillingActor.Require(keys.ClientId == destination.ClientId, 422, "PAYOS_DESTINATION_INVALID");
    }

    public async Task TenantAsync(TenantPaymentConfiguration c, PaymentProvider provider, CancellationToken ct)
    {
        BillingActor.Require(!string.IsNullOrWhiteSpace(c.SecretReference), 422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        if (c.SecretReference!.StartsWith(MerchantReferences.Prefix, StringComparison.Ordinal))
        {
            var id = MerchantReferences.Parse(c.SecretReference) ?? throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
            var stored = await source.FindAsync(id, ct);
            BillingActor.Require(stored is not null && stored.ScopeId == c.TenantId, 422, "PAYMENT_DESTINATION_UNAVAILABLE");
            MerchantReferences.Bind(stored!, provider, c.DestinationReference, c.TenantPaymentConfigurationId);
        }
        else
            await source.AuthorizeLegacyTenantAsync(c.SecretReference, provider, c.TenantId, ct);
        var destination = await payOsRuntime.DestinationAsync(c.DestinationReference, c.SecretReference, ct);
        var keys = await payOsSecrets.ResolveAsync(destination.SecretReference, ct);
        BillingActor.Require(keys.ClientId == destination.ClientId, 422, "PAYOS_DESTINATION_INVALID");
    }
}
