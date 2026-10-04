using BizConnect.BillingPayment.Application.Configuration;

namespace BizConnect.BillingPayment.Infrastructure.Identity;

public sealed class UnconfiguredBillingIdentityVerifier : IBillingIdentityVerifier
{
    public Task<BillingIdentity?> VerifyAsync(string bearer,CancellationToken ct) =>
        throw new BillingException(503,"TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED");
}