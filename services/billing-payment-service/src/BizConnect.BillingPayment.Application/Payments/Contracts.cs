using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Payments;

public sealed record CreatePaymentIntent(Guid ClientRequestId);
public sealed record PaymentIntentView(Guid PaymentIntentId, Guid InvoiceId, Guid ClientRequestId, decimal RequestedAmount,
    string Currency, PaymentIntentStatus Status, string? ProviderReference, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record InvoicePaymentView(Guid InvoiceId, InvoiceStatus Status, string Currency, decimal TotalAmount,
    decimal PaidAmount, decimal RemainingAmount, DateTimeOffset? PaidAt, long Version);
public sealed record PaymentStatusView(PaymentIntentView Intent, InvoicePaymentView Invoice);
public sealed record PaymentLaunch(PaymentIntentView Intent, string? PayUrl = null);
public sealed record MoMoDestination(string PartnerCode, string SecretReference, Uri Endpoint, Uri RedirectUrl, Uri IpnUrl);
public interface IMoMoRuntime
{
    Task<MoMoDestination> DestinationAsync(string merchant, string reference, CancellationToken ct);
    Task<MoMoDestination> PlatformAsync(CancellationToken ct);
}
public sealed class MoMoCredentials(string accessKey, string secretKey)
{
    public string AccessKey { get; } = accessKey;
    public string SecretKey { get; } = secretKey;
    public override string ToString() => "[REDACTED]";
}
public interface IMoMoSecretResolver { Task<MoMoCredentials> ResolveAsync(string reference, CancellationToken ct); }
public sealed record MoMoOrder(string RequestId, string OrderId, long Amount, string OrderInfo);
public sealed record MoMoCreateResult(int ResultCode, string? PayUrl);
public sealed record MoMoVerifiedResult(string PartnerCode, string OrderId, string RequestId, long Amount, long TransId,
    int ResultCode, long ResponseTime);
public interface IMoMoPaymentClient
{
    Task<MoMoCreateResult> CreateAsync(MoMoDestination destination, MoMoOrder order, CancellationToken ct);
    Task<MoMoVerifiedResult> QueryAsync(MoMoDestination destination, MoMoOrder order, CancellationToken ct, bool allowAmountMismatch = false);
    Task<MoMoRefundResult> RefundAsync(MoMoDestination destination, MoMoRefundOrder order, CancellationToken ct);
    Task<MoMoRefundResult> QueryRefundAsync(MoMoDestination destination, MoMoRefundOrder order, CancellationToken ct);
    Task<MoMoVerifiedResult> VerifyIpnAsync(MoMoDestination destination, MoMoOrder order, MoMoIpn request, CancellationToken ct);
}
// Nullable required fields preserve the distinction between missing and a protocol value of zero.
public sealed class MoMoIpn
{
    public string? PartnerCode { get; set; }
    public string? OrderId { get; set; }
    public string? RequestId { get; set; }
    public long? Amount { get; set; }
    public long? TransId { get; set; }
    public int? ResultCode { get; set; }
    public long? ResponseTime { get; set; }
    public string? OrderInfo { get; set; }
    public string? OrderType { get; set; }
    public string? PayType { get; set; }
    public string? ExtraData { get; set; }
    public string? Message { get; set; }
    public string? Signature { get; set; }
}
public interface IPaymentStore
{
    Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct);
    Task LockInvoiceAsync(Guid id, CancellationToken ct);
    Task LockProviderTransactionAsync(string id, CancellationToken ct);
    Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct);
    Task<PaymentIntent?> ByRequestAsync(Guid id, CancellationToken ct);
    Task<PaymentIntent?> IntentAsync(Guid id, CancellationToken ct);
    Task<PaymentIntent?> ByOrderAsync(string order, CancellationToken ct);
    Task<PaymentChannel?> ChannelAsync(CancellationToken ct);
    Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, CancellationToken ct);
    Task<TenantPaymentConfiguration?> DefaultAsync(Guid tenant, Guid channel, CancellationToken ct);
    Task<PaymentTransaction?> TransactionAsync(string providerId, CancellationToken ct);
    Task<PaymentWebhookEvent?> WebhookAsync(string eventId, CancellationToken ct);
    Task<decimal> AllocatedAsync(Guid invoice, CancellationToken ct);
    void AddIntent(PaymentIntent intent);
    void AddTransaction(PaymentTransaction transaction, PaymentAllocation allocation);
    void AddWebhook(PaymentWebhookEvent webhook);
    void AddTransition(InvoiceStatusHistory history, OutboxMessage outgoing);
    Task SaveAsync(CancellationToken ct);
}
