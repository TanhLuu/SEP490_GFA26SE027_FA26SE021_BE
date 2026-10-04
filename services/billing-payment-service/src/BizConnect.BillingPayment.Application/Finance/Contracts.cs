using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
namespace BizConnect.BillingPayment.Application.Finance;

public sealed record TransactionView(Guid PaymentTransactionId, TransactionType TransactionType, decimal Amount,
    string Currency, PaymentTransactionStatus Status, DateTimeOffset? OccurredAt, DateTimeOffset? VerifiedAt);
public sealed record RefundRequest(Guid RefundId, decimal Amount, string Reason);
public sealed record RefundView(Guid RefundId, Guid InvoiceId, Guid OriginalTransactionId, decimal Amount, string Reason,
    RefundStatus Status, string? ProviderRefundId, DateTimeOffset RequestedAt, DateTimeOffset? CompletedAt);
public sealed record ReceiptView(Guid ReceiptId, Guid InvoiceId, Guid PaymentTransactionId, string ReceiptNumber, DateTimeOffset IssuedAt, string? ObjectKey);
public sealed record ReconciliationRequest(Guid BatchId, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd);
public sealed record ReconciliationItemView(Guid ItemId, Guid? PaymentTransactionId, string ProviderTransactionId,
    decimal ProviderAmount, decimal? SystemAmount, MatchStatus MatchStatus, string? Note);
public sealed record ReconciliationView(Guid BatchId, PaymentProvider ProviderCode, DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd, ReconciliationStatus Status, DateTimeOffset? ClosedAt, IReadOnlyList<ReconciliationItemView> Items);
public sealed record MoMoRefundOrder(string RequestId, string OrderId, long OriginalTransId, long Amount, string Description);
public sealed record MoMoRefundResult(string PartnerCode, string OrderId, long Amount, long TransId, int ResultCode, long ResponseTime);
public interface IFinancialStore
{
    Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct);
    Task LockInvoiceAsync(Guid id, CancellationToken ct);
    Task LockProviderAsync(string id, CancellationToken ct);
    Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct);
    Task<PaymentTransaction?> TransactionAsync(Guid id, CancellationToken ct);
    Task<PaymentTransaction?> ProviderTransactionAsync(string id, CancellationToken ct);
    Task<Page<PaymentTransaction>> TransactionsAsync(Guid invoiceId, int page, int size, CancellationToken ct);
    Task<Receipt?> ReceiptAsync(Guid id, CancellationToken ct);
    Task<Receipt?> ReceiptByTransactionAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Receipt>> ReceiptsAsync(Guid invoice, CancellationToken ct);
    Task<Refund?> RefundAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Refund>> RefundsAsync(Guid invoice, CancellationToken ct);
    Task<decimal> ReservedAsync(Guid transaction, Guid? except, CancellationToken ct);
    Task<decimal> RefundedAsync(Guid invoice, CancellationToken ct);
    Task<ReconciliationBatch?> BatchAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<ReconciliationItem>> ItemsAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<PaymentIntent>> IntentsAsync(DateTimeOffset start, DateTimeOffset end, CancellationToken ct);
    Task<PaymentTransaction?> PaymentAsync(Guid intent, CancellationToken ct);
    void Add(object entity);
    Task SaveAsync(CancellationToken ct);
}
