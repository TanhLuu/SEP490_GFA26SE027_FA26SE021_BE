using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.UnitTests;
// Existing legacy-intent fixtures have no persisted merchant credential.
public sealed class NoMerchantCredentials : IMerchantCredentialSource
{
    public Task<MerchantCredential?> CurrentPlatformAsync(PaymentProvider provider, CancellationToken ct) => Task.FromResult<MerchantCredential?>(null);
    public Task<MerchantCredential?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult<MerchantCredential?>(null);
    public Task<PayOsCredentials?> PayOsAsync(string reference, CancellationToken ct) => Task.FromResult<PayOsCredentials?>(null);
    public Task AuthorizeLegacyTenantAsync(string reference, PaymentProvider provider, Guid tenantId, CancellationToken ct) => Task.CompletedTask;
}
