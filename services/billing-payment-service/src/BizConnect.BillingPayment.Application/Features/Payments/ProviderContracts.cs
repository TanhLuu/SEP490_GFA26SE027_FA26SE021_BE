using BizConnect.BillingPayment.Application.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.Payments;
/// <summary>
/// Fallback gateway when SA has not selected an active channel (`Payments:Provider`); existing
/// intents always settle through the provider of the channel they were created on.
/// </summary>
public interface IPaymentProviderSelection
{
    PaymentProvider Canonical { get; }
}

public enum PaymentOutcome
{
    Unknown,
    Pending,
    Succeeded,
    Failed
}

/// <summary>
/// Provider-neutral, already verified payment fact (HMAC-checked notification or authenticated provider query).
/// <paramref name = "RequestVerified"/> carries the provider-specific correlation of the original request.
/// </summary>
public sealed record VerifiedPayment(PaymentProvider Provider, string Merchant, string OrderId, bool RequestVerified, long Amount, string? TransactionId, PaymentOutcome Outcome, DateTimeOffset? OccurredAt, string EventId, string? ProviderStatus = null, long? ProviderAmountPaid = null, PayOsPaymentDetails? Details = null)
{
    public static VerifiedPayment FromPayOs(string clientId, PayOsPaymentState s)
    {
        var outcome = s.Status switch
        {
            "PAID" when s.AmountPaid == s.Amount && s.PaidAt is not null && !string.IsNullOrWhiteSpace(s.Reference) && (s.Details is null || s.Details.Transactions.Sum(t => (decimal)t.Amount) == s.AmountPaid && s.Details.Transactions.All(t => t.OccurredAt is not null)) => PaymentOutcome.Succeeded,
            "CANCELLED" or "EXPIRED" => PaymentOutcome.Failed,
            "PENDING" or "PROCESSING" or "UNDERPAID" or "PAID" => PaymentOutcome.Pending,
            _ => PaymentOutcome.Unknown
        };
        var order = s.OrderCode.ToString(CultureInfo.InvariantCulture);
        var eventId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("PAYOS:" + clientId + ":" + order + ":" + (s.Reference ?? "") + ":" + s.Status)));
        // Prefixed so provider references stay recognizable under the global unique index.
        var transaction = string.IsNullOrWhiteSpace(s.Reference) ? null : "PAYOS-" + s.Reference;
        return new(PaymentProvider.PAYOS, clientId, order, true, s.Amount, transaction, outcome, s.PaidAt, eventId, s.Status, s.AmountPaid, s.Details);
    }
}

// ── PayOS (payos.vn): bank-transfer checkout over VietQR ────────────────────────────────────────────
/// <summary>Merchant destination: PayOS client id plus the reference of its credentials (never the secrets).</summary>
public sealed record PayOsDestination(string ClientId, string SecretReference, Uri Endpoint, Uri ReturnUrl, Uri CancelUrl);
public interface IPayOsRuntime
{
    PayOsDestination ForBrowser(PayOsDestination destination, string? origin) => string.IsNullOrWhiteSpace(origin) ? destination : throw new BizConnect.BillingPayment.Application.Common.BillingException(422, "PAYOS_RETURN_ORIGIN_NOT_ALLOWED");
    Task<PayOsDestination> PlatformAsync(CancellationToken ct);
    Task<PayOsDestination> LegacyPlatformAsync(CancellationToken ct) => PlatformAsync(ct);
    Task<PayOsDestination> DestinationAsync(string clientId, string reference, CancellationToken ct);
}

public sealed class PayOsCredentials(string clientId, string apiKey, string checksumKey)
{
    public string ClientId { get; } = clientId;
    public string ApiKey { get; } = apiKey;
    public string ChecksumKey { get; } = checksumKey;

    public override string ToString() => "[REDACTED]";
}

public interface IPayOsSecretResolver
{
    Task<PayOsCredentials> ResolveAsync(string reference, CancellationToken ct);
}

/// <summary>PayOS order: numeric order code (≤ 2^53-1), VND amount and a short transfer description (≤ 25 chars).</summary>
public sealed record PayOsOrder(long OrderCode, long Amount, string Description, DateTimeOffset? ExpiresAt = null, string? InvoiceNumber = null);
public sealed record PayOsCreateResult(bool Accepted, string? CheckoutUrl, PayOsPaymentDetails? Details = null);
/// <summary>Authoritative payment-link state from the PayOS API.</summary>
public sealed record PayOsPaymentState(long OrderCode, long Amount, long AmountPaid, string Status, string? Reference, DateTimeOffset? PaidAt, string? CheckoutUrl = null, PayOsPaymentDetails? Details = null);
public interface IPayOsClient
{
    Task<PayOsCreateResult> CreateAsync(PayOsDestination destination, PayOsOrder order, CancellationToken ct);
    Task<PayOsPaymentState> QueryAsync(PayOsDestination destination, long orderCode, CancellationToken ct);
    Task<PayOsPaymentState> CancelAsync(PayOsDestination destination, long orderCode, CancellationToken ct);
    /// <summary>Checks the webhook `signature` over its `data` object with the merchant checksum key.</summary>
    Task<bool> VerifyWebhookAsync(PayOsDestination destination, System.Text.Json.JsonElement data, string signature, CancellationToken ct);
}
