using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
public sealed record TransactionView(Guid PaymentTransactionId, TransactionType TransactionType, decimal Amount, PaymentTransactionStatus Status, DateTimeOffset? OccurredAt, DateTimeOffset? VerifiedAt);
public sealed record ReceiptView(Guid ReceiptId, Guid InvoiceId, Guid PaymentTransactionId, string ReceiptNumber, DateTimeOffset IssuedAt);
/// <summary>One payment attempt (checkout) on an invoice, including cancelled or failed ones; never provider secrets.</summary>
public sealed record PaymentAttemptView(Guid PaymentIntentId, decimal Amount, PaymentIntentStatus Status, PaymentProvider Provider, string? ProviderReference, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, DateTimeOffset? PaidAt, string? ProviderStatus = null, decimal? ProviderAmountPaid = null, DateTimeOffset? ExpiresAt = null, DateTimeOffset? ProviderSyncedAt = null, [property: System.Text.Json.Serialization.JsonIgnore] string? ProviderDetailsJson = null)
{
    public BizConnect.BillingPayment.Application.Features.Payments.PayOsPaymentDetails? ProviderDetails => BizConnect.BillingPayment.Application.Features.Payments.PayOsPaymentDetails.Read(ProviderDetailsJson);
}

public interface IFinancialStore
{
    Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct);
    Task LockInvoiceAsync(Guid id, CancellationToken ct);
    Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct);
    Task<PaymentTransaction?> TransactionAsync(Guid id, CancellationToken ct);
    Task<Receipt?> ReceiptAsync(Guid id, CancellationToken ct);
    Task<Receipt?> ReceiptByTransactionAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Receipt>> ReceiptsAsync(Guid invoice, CancellationToken ct);
    void Add(object entity);
    Task SaveAsync(CancellationToken ct);
}

public interface IFinancialHistoryStore
{
    Task<Page<PaymentTransaction>> TransactionsAsync(Guid invoiceId, int page, int size, CancellationToken ct);
    Task<IReadOnlyList<PaymentAttemptView>> PaymentAttemptsAsync(Guid invoiceId, CancellationToken ct);
}
