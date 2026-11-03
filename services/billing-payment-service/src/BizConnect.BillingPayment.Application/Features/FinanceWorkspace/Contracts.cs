using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
public sealed class FinanceInvoiceQuery
{
    public Guid? TenantId { get; init; }
    public InvoiceSourceType? SourceType { get; init; }
    public InvoiceStatus? Status { get; init; }
    public string? Search { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public string DateField { get; init; } = "CREATED";
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public int UnlinkedPage { get; init; } = 1;
}

public sealed record FinanceInvoiceFilter(Guid? TenantId, InvoiceSourceType? SourceType, InvoiceStatus? Status, string? Search, DateTimeOffset? From, DateTimeOffset? To, string DateField, int Page, int PageSize, int UnlinkedPage = 1);
public sealed record FinanceSummary(int InvoiceCount, int UnpaidInvoiceCount, int PaidInvoiceCount, decimal RemainingAmount, decimal PlatformReceivedAmount, decimal AssociationReceivedAmount);
public sealed record FinanceInvoiceRow(InvoiceResultV1 Invoice, DateTimeOffset CreatedAt, decimal RemainingAmount, int AttemptCount, int VerifiedTransactionCount, PaymentIntentStatus? LatestAttemptStatus, bool CanCancel);
public sealed record FinanceInvoicePage(IReadOnlyList<FinanceInvoiceRow> Items, int PageNumber, int PageSize, int Total, FinanceSummary Summary, Page<FinanceTransactionView> UnlinkedTransactions);
public sealed record FinanceTransactionView(Guid PaymentTransactionId, Guid? PaymentIntentId, string? ProviderTransactionId, TransactionType TransactionType, PaymentTransactionStatus Status, decimal Amount, DateTimeOffset? OccurredAt, DateTimeOffset? VerifiedAt, DateTimeOffset CreatedAt);
public sealed record FinanceAttemptView(PaymentAttemptView Attempt, bool CanRefresh);
public sealed record FinanceInvoiceDetail(InvoiceDetail Invoice, DateTimeOffset CreatedAt, decimal RemainingAmount, bool CanCancel, Page<FinanceAttemptView> Attempts, Page<FinanceTransactionView> Transactions, IReadOnlyList<ReceiptView> Receipts);
public interface IFinanceWorkspaceStore
{
    Task<FinanceInvoicePage> ListAsync(FinanceInvoiceFilter filter, FinanceProjection projection, CancellationToken ct);
    Task<FinanceInvoiceDetail?> DetailAsync(Guid invoiceId, int attemptPage, int transactionPage, int pageSize, FinanceProjection projection, CancellationToken ct);
}

public sealed record FinanceProjection(Func<Invoice, InvoiceResultV1> View, Func<Invoice, decimal> Remaining, Func<Invoice, bool> CanCancel, Func<PaymentAttemptView, bool> CanRefresh);
