using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;

namespace BizConnect.BillingPayment.Infrastructure.Identity;

// No trusted service authentication contract/key is configured. Never infer trust from token text or identity headers.
public sealed class UnconfiguredBillingServiceIdentityVerifier : IBillingServiceIdentityVerifier
{
    public Task<BillingServiceIdentity?> VerifyAsync(string bearer, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        throw new BillingException(503, "TRUSTED_SERVICE_AUTHENTICATION_NOT_CONFIGURED");
    }
}
