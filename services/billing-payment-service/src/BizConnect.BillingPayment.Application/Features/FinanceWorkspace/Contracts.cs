using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
public sealed class FinanceInvoiceQuery
{
    public Guid? TenantId { get; init; }
    public InvoiceSourceType? SourceType { get; init; }
    public InvoiceStatus? Status { get; init; }
    /// <summary>Only issued invoices past their due date with money still owed.</summary>
    public bool OverdueOnly { get; init; }
    /// <summary>Leaves out issued invoices past their due date, which can no longer be paid.</summary>
    public bool ExcludeOverdue { get; init; }
    public string? Search { get; init; }
    /// <summary>Comma-separated association IDs whose names match Search (resolved by Platform).</summary>
    public string? SearchTenantIds { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public string DateField { get; init; } = "CREATED";
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public int UnlinkedPage { get; init; } = 1;
}

public sealed record FinanceInvoiceFilter(Guid? TenantId, InvoiceSourceType? SourceType, InvoiceStatus? Status, string? Search, DateTimeOffset? From, DateTimeOffset? To, string DateField, int Page, int PageSize, int UnlinkedPage = 1, IReadOnlyCollection<Guid>? SearchTenantIds = null, bool OverdueOnly = false, bool ExcludeOverdue = false);
public sealed record FinanceSummary(int InvoiceCount, int UnpaidInvoiceCount, int PaidInvoiceCount, decimal RemainingAmount, decimal PlatformReceivedAmount, decimal AssociationReceivedAmount);
public sealed record FinanceInvoicePage(IReadOnlyList<InvoiceResultV1> Items, int PageNumber, int PageSize, int Total, FinanceSummary Summary, Page<FinanceTransactionView> UnlinkedTransactions);
public sealed record FinanceTransactionView(Guid PaymentTransactionId, Guid? PaymentIntentId, string? ProviderTransactionId, TransactionType TransactionType, PaymentTransactionStatus Status, decimal Amount, DateTimeOffset? OccurredAt, DateTimeOffset? VerifiedAt, DateTimeOffset CreatedAt);
public sealed record FinanceInvoiceDetail(InvoiceDetail Invoice, bool CanCancel);
public interface IFinanceWorkspaceStore
{
    Task<FinanceInvoicePage> ListAsync(FinanceInvoiceFilter filter, CancellationToken ct);
    Task<FinanceInvoiceDetail?> DetailAsync(Guid invoiceId, CancellationToken ct);
}
public interface IFinanceTenantLookup
{
    Task<IReadOnlyList<Guid>> SearchAsync(string search, CancellationToken ct);
}

