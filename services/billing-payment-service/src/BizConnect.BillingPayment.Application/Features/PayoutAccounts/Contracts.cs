using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts;
public sealed class PayoutAccountInput
{
    public Guid? ExpectedVersion { get; init; }
    public string MerchantId { get; init; } = string.Empty;
    public string? ApiKey { get; init; }
    public string? ChecksumKey { get; init; }
    public override string ToString() => "[REDACTED]";
}
public sealed record PayoutAccountView(Guid? PayoutAccountId, string? MerchantId, bool CredentialConfigured, ActiveStatus? Status, Guid? Version, DateTimeOffset? UpdatedAt, string? WebhookStatus = null);
public sealed record PayoutAvailability(bool Available, string? ProviderCode, string? DisplayName);
public static class WebhookRegistration
{
    public const string Registered = "REGISTERED";
    /// <summary>No public webhook URL is configured (`PayOS:WebhookUrl`); nothing was sent.</summary>
    public const string NotConfigured = "NOT_CONFIGURED";
    /// <summary>The provider refused the URL, e.g. it could not reach it or the keys are wrong.</summary>
    public const string Rejected = "REJECTED";
    public const string Unavailable = "UNAVAILABLE";
    /// <summary>`PayOS:WebhookUrl` is set but is not a public HTTPS URL.</summary>
    public const string InvalidUrl = "URL_INVALID";
}

/// <summary>Points the merchant's provider account at the Billing webhook. Never throws for provider failures.</summary>
public interface IWebhookRegistrar
{
    Task<string> RegisterAsync(PaymentProvider provider, string merchant, MerchantSecrets keys, CancellationToken ct);
}

public sealed record ProtectedMerchantKeys(byte[] Ciphertext, string KeyVersion);
public sealed class MerchantSecrets
{
    public string? ApiKey { get; init; }
    public string? ChecksumKey { get; init; }

    public override string ToString() => "[REDACTED]";
}

public interface IMerchantCipher
{
    ProtectedMerchantKeys Protect(MerchantSecrets secrets, PayoutAccount binding);
    MerchantSecrets Unprotect(PayoutAccount binding);
}


public interface IPayoutAccountStore
{
    Task<T> InScopeTransactionAsync<T>(Guid? tenant, Func<Task<T>> action, CancellationToken ct);
    Task<PayoutAccount?> LatestAsync(Guid? tenant, CancellationToken ct);
    Task<PayoutAccount?> ActiveAsync(Guid? tenant, CancellationToken ct);
    Task<PayoutAccount?> FindAsync(Guid id, CancellationToken ct);
    void Add(PayoutAccount account);
    Task SaveAsync(CancellationToken ct);
}
public interface IPayoutAccountSource
{
    Task<PayoutAccount?> CurrentPlatformAsync(CancellationToken ct);
    Task<PayoutAccount?> FindAsync(Guid id, CancellationToken ct);
    Task<PayOsCredentials?> PayOsAsync(string reference, CancellationToken ct);
}
public static class PayoutReferences
{
    public const string Prefix = "secret://billing/payout/";
    public static string Of(Guid id) => Prefix + id.ToString("N");
    public static Guid? Parse(string value) => value.StartsWith(Prefix, StringComparison.Ordinal) && Guid.TryParseExact(value[Prefix.Length..], "N", out var id) ? id : null;
}
