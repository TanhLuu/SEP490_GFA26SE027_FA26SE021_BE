using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.Payments;
/// <param name = "ReturnPath">Page of the web app the payer returns to after PayOS (relative, /business/ or /association/).</param>
public sealed record CreatePaymentIntent(Guid ClientRequestId, string? ReturnOrigin = null, Guid? RegistrationId = null, string? ReturnPath = null);
public sealed record PaymentIntentView(Guid PaymentIntentId, Guid InvoiceId, Guid ClientRequestId, decimal RequestedAmount, PaymentIntentStatus Status, string? ProviderReference, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string? ProviderStatus = null, decimal? ProviderAmountPaid = null, DateTimeOffset? ExpiresAt = null, DateTimeOffset? ProviderSyncedAt = null, PayOsPaymentDetails? ProviderDetails = null);
public sealed record InvoicePaymentView(Guid InvoiceId, InvoiceStatus Status, decimal TotalAmount, decimal PaidAmount, decimal RemainingAmount, DateTimeOffset? PaidAt, long Version, InvoiceSourceType? SourceType = null, Guid? SourceId = null, Guid? TenantId = null, string? InvoiceNumber = null, DateTimeOffset? IssuedAt = null, DateTimeOffset? DueAt = null);
public sealed record PaymentStatusView(PaymentIntentView Intent, InvoicePaymentView Invoice);
public sealed record PaymentLaunch(PaymentIntentView Intent, string? PayUrl = null);
public sealed record CancelPlatformPayment(Guid ClientRequestId, string Reason);
public sealed record PaymentCancellationView(Guid InvoiceId, InvoiceStatus Status);
public interface IPaymentStore
{
    Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct);
    Task<IReadOnlyList<PaymentIntent>> InvoiceIntentsAsync(Guid invoice, CancellationToken ct);
    Task LockInvoiceAsync(Guid id, CancellationToken ct);
    Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct);
    Task<PaymentIntent?> ByRequestAsync(Guid id, CancellationToken ct);
    Task<PaymentIntent?> IntentAsync(Guid id, CancellationToken ct);
    Task<PaymentIntent?> ByOrderAsync(string order, CancellationToken ct);
    void AddIntent(PaymentIntent intent);
    Task SaveAsync(CancellationToken ct);
}

public interface IPaymentConfigurationStore
{
    /// <summary>The platform channel for new subscription payments (see IPaymentProviderSelection).</summary>
    Task<PaymentChannel?> ChannelAsync(CancellationToken ct);
    Task<PaymentChannel?> ChannelByIdAsync(Guid id, CancellationToken ct);
    Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<TenantPaymentConfiguration>> DefaultsForTenantAsync(Guid tenant, CancellationToken ct);
}

public interface IPaymentSettlementStore
{
    Task LockProviderTransactionAsync(string id, CancellationToken ct);
    Task<PaymentTransaction?> TransactionAsync(string providerId, CancellationToken ct);
    Task<PaymentWebhookEvent?> WebhookAsync(PaymentProvider provider, string eventId, CancellationToken ct);
    Task<decimal> AllocatedAsync(Guid invoice, CancellationToken ct);
    Task<Receipt?> ReceiptByTransactionAsync(Guid transactionId, CancellationToken ct);
    void AddReceipt(Receipt receipt);
    void AddTransaction(PaymentTransaction transaction, PaymentAllocation allocation);
    void AddWebhook(PaymentWebhookEvent webhook);
    void AddTransition(InvoiceStatusHistory history, OutboxMessage outgoing);
}

public interface IEventFeeCancellationStore
{
    Task<IReadOnlyList<Invoice>> EventFeeInvoicesAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct);
}
