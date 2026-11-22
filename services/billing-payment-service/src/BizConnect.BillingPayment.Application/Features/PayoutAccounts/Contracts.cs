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
    /// <summary>NAPAS BIN of the bank (6 digits), as listed by VietQR.</summary>
    public string BankBin { get; init; } = string.Empty;
    public string BankName { get; init; } = string.Empty;
    public string AccountNumber { get; init; } = string.Empty;
    public string AccountHolder { get; init; } = string.Empty;
    /// <summary>IAM step-up proof for purpose <c>payout-account</c>: whoever saves must have just re-entered the password.</summary>
    public string? StepUpToken { get; init; }
    public override string ToString() => "[REDACTED]";
}
/// <summary>One receiving account (never its keys). Review fields matter for associations; the platform account is approved on save.</summary>
public sealed record PayoutAccountView(Guid? PayoutAccountId, string? MerchantId, bool CredentialConfigured, ActiveStatus? Status, Guid? Version, DateTimeOffset? UpdatedAt, string? WebhookStatus = null)
{
    public Guid? TenantId { get; init; }
    public PayoutReviewStatus? ReviewStatus { get; init; }
    public string? BankBin { get; init; }
    public string? BankName { get; init; }
    public string? AccountNumber { get; init; }
    public string? AccountHolder { get; init; }
    public string? ProviderBankBin { get; init; }
    public string? ProviderAccountNumber { get; init; }
    public string? ProviderAccountName { get; init; }
    public DateTimeOffset? ProviderCheckedAt { get; init; }
    /// <summary>Whether the holder PayOS reported matches the declared holder (accents, case and spacing ignored).</summary>
    public bool? HolderMatches { get; init; }
    /// <summary>Whether PayOS reports the declared bank / number. A different number is expected for VietQR Pro intermediary accounts.</summary>
    public bool? BankMatches { get; init; }
    public bool? NumberMatches { get; init; }
    public Guid? SubmittedBy { get; init; }
    public DateTimeOffset? SubmittedAt { get; init; }
    public Guid? ReviewedBy { get; init; }
    public DateTimeOffset? ReviewedAt { get; init; }
    public string? ReviewNote { get; init; }
    /// <summary>Set while a Super Admin keeps this account from receiving money.</summary>
    public DateTimeOffset? LockedAt { get; init; }
    public Guid? LockedBy { get; init; }
    public DateTimeOffset? CreatedAt { get; init; }
}
/// <summary>
/// Receiving setup of one scope: <c>Current</c> is the approved account (receiving, or stopped), <c>Request</c> the newest
/// submission still waiting for, or refused by, the Super Admin. <c>Version</c> guards the next change.
/// </summary>
public sealed record PayoutSetupView(PayoutAccountView? Current, PayoutAccountView? Request, Guid? Version, string? WebhookStatus = null);
public sealed record PayoutAvailability(bool Available, string? ProviderCode, string? DisplayName);
/// <summary>Reads, with the given keys, the bank account PayOS pays out to: a short test payment request is created and cancelled at once.</summary>
public interface IPayOsAccountProbe
{
    Task<PayOsBankAccount> ProbeAsync(string merchantId, MerchantSecrets keys, CancellationToken ct);
}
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
    /// <summary>The account, tracked for an update in the current transaction.</summary>
    Task<PayoutAccount?> TrackedAsync(Guid id, CancellationToken ct);
    /// <summary>Accounts of one scope (null = platform) newest first, or of every association with <paramref name="everyTenant"/>.</summary>
    Task<IReadOnlyList<PayoutAccount>> ListAsync(Guid? tenant, PayoutReviewStatus? status, int limit, CancellationToken ct, bool everyTenant = false);
    void Add(PayoutAccount account);
    /// <summary>Outbox event committed with the next save.</summary>
    void AddEvent(OutboxMessage message);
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
