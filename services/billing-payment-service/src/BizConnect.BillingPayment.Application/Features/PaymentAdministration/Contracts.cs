using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.PaymentAdministration;
public sealed class PaymentReportQuery
{
    public Guid? TenantId { get; init; }
    public InvoiceSourceType? SourceType { get; init; }
    public PaymentTransactionStatus? Status { get; init; }
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record PaymentReportFilter(Guid? TenantId, InvoiceSourceType? SourceType, PaymentTransactionStatus? Status, DateTimeOffset From, DateTimeOffset To, int Page, int PageSize);
public sealed record TransactionLogRow(Guid PaymentTransactionId, Guid? InvoiceId, string? InvoiceNumber, Guid? TenantId, InvoiceSourceType? SourceType, TransactionType TransactionType, PaymentTransactionStatus Status, decimal Amount, DateTimeOffset? OccurredAt, DateTimeOffset? VerifiedAt, DateTimeOffset CreatedAt);
public interface IPaymentAdministrationStore
{
    Task<Page<TransactionLogRow>> TransactionsAsync(PaymentReportFilter filter, CancellationToken ct);
}
