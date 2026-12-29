using System.Collections.Concurrent;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.IntegrationTests.Fixtures;

public sealed class TestBillingIdentityVerifier : IBillingIdentityVerifier
{
    private static readonly ConcurrentDictionary<string, BillingIdentity> Identities = new(StringComparer.Ordinal);

    public static string Register(BillingIdentity identity)
    {
        var token = "test_token_" + Guid.NewGuid().ToString("N");
        Identities[token] = identity;
        return token;
    }

    public static void Clear() => Identities.Clear();

    public Task<BillingIdentity?> VerifyAsync(string bearer, CancellationToken ct)
    {
        if (Identities.TryGetValue(bearer, out var identity))
            return Task.FromResult<BillingIdentity?>(identity);

        return Task.FromResult<BillingIdentity?>(null);
    }
}

public sealed class TestPayOsSecretResolver : IPayOsSecretResolver
{
    public const string DefaultChecksumKey = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    public const string DefaultClientId = "test_merchant_client_id";
    public const string DefaultApiKey = "test_merchant_api_key";

    public string ChecksumKey { get; set; } = DefaultChecksumKey;
    public string ClientId { get; set; } = DefaultClientId;
    public string ApiKey { get; set; } = DefaultApiKey;

    public Task<PayOsCredentials> ResolveAsync(string reference, CancellationToken ct) =>
        Task.FromResult(new PayOsCredentials(ClientId, ApiKey, ChecksumKey));
}

public sealed class TestPaymentActivityGuard : IPaymentActivityGuard, ITenantActivityGuard
{
    public Task EnsureAsync(Invoice invoice, CancellationToken ct) => Task.CompletedTask;
    public Task EnsureTenantAsync(Guid tenantId, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Stands in for the PayOS account check, the PayOS webhook registration and the password proof issued by IAM.</summary>
public sealed class TestReceivingAccountServices : IPayOsAccountProbe, IWebhookRegistrar, IStepUpVerifier
{
    public const string Proof = "test-step-up-proof";
    public List<string> RegisteredMerchants { get; } = [];

    public Task<PayOsBankAccount> ProbeAsync(string merchantId, MerchantSecrets keys, CancellationToken ct) =>
        Task.FromResult(new PayOsBankAccount("970405", "1234567890", "HIEP HOI THU NGHIEM"));

    public Task<string> RegisterAsync(PaymentProvider provider, string merchant, MerchantSecrets keys, CancellationToken ct)
    {
        RegisteredMerchants.Add(merchant);
        return Task.FromResult(WebhookRegistration.Registered);
    }

    public Task<bool> VerifyAsync(string? proof, Guid accountId, string purpose, CancellationToken ct) =>
        Task.FromResult(proof == Proof && purpose == PayoutAccountActions.StepUpPurpose);
}
