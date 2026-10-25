using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Finance;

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
public sealed record FinanceInvoiceFilter(Guid? TenantId, InvoiceSourceType? SourceType, InvoiceStatus? Status,
    string? Search, DateTimeOffset? From, DateTimeOffset? To, string DateField, int Page, int PageSize, int UnlinkedPage = 1);
public sealed record FinanceSummary(int InvoiceCount, int UnpaidInvoiceCount, int PaidInvoiceCount,
    decimal RemainingAmount, decimal PlatformReceivedAmount, decimal AssociationReceivedAmount);
public sealed record FinanceInvoiceRow(InvoiceResultV1 Invoice, DateTimeOffset CreatedAt, decimal RemainingAmount,
    int AttemptCount, int VerifiedTransactionCount, PaymentIntentStatus? LatestAttemptStatus, bool CanCancel);
public sealed record FinanceInvoicePage(IReadOnlyList<FinanceInvoiceRow> Items, int PageNumber, int PageSize,
    int Total, FinanceSummary Summary, Page<FinanceTransactionView> UnlinkedTransactions);
public sealed record FinanceTransactionView(Guid PaymentTransactionId, Guid? PaymentIntentId, string? ProviderTransactionId,
    TransactionType TransactionType, PaymentTransactionStatus Status, decimal Amount,
    DateTimeOffset? OccurredAt, DateTimeOffset? VerifiedAt, DateTimeOffset CreatedAt);
public sealed record FinanceAttemptView(PaymentAttemptView Attempt, bool CanRefresh);
public sealed record FinanceInvoiceDetail(InvoiceDetail Invoice, DateTimeOffset CreatedAt, decimal RemainingAmount,
    bool CanCancel, Page<FinanceAttemptView> Attempts, Page<FinanceTransactionView> Transactions, IReadOnlyList<ReceiptView> Receipts);
public interface IFinanceWorkspaceStore
{
    Task<FinanceInvoicePage> ListAsync(FinanceInvoiceFilter filter, CancellationToken ct);
    Task<FinanceInvoiceDetail?> DetailAsync(Guid invoiceId, int attemptPage, int transactionPage, int pageSize, CancellationToken ct);
}

/// <summary>SA's invoice-centred read model. Provider reports never substitute for verified invoice money.</summary>
public sealed class FinanceWorkspaceService(IBillingActor actor, IFinanceWorkspaceStore store)
{
    private void Authorize()
    {
        var identity = actor.Identity;
        BillingActor.Require(identity is not null, 401, "UNAUTHENTICATED");
        BillingActor.Require(identity is { RoleKind: "SYSTEM", RoleCode: "SUPER_ADMIN", ScopeType: "PLATFORM" },
            403, "PLATFORM_FINANCE_FORBIDDEN");
    }
    private static void Page(int page, int size) => BillingActor.Require(page is >= 1 and <= 100000 && size is >= 1 and <= 100,
        400, "INVALID_PAGINATION");
    public Task<FinanceInvoicePage> ListAsync(FinanceInvoiceQuery query, CancellationToken ct)
    {
        Authorize(); Page(query.Page, query.PageSize); Page(query.UnlinkedPage, query.PageSize);
        BillingActor.Require(query.TenantId != Guid.Empty &&
            (query.SourceType is null || Enum.IsDefined(query.SourceType.Value)) &&
            (query.Status is null || Enum.IsDefined(query.Status.Value)) && query.DateField is "CREATED" or "PAID",
            400, "INVALID_FINANCE_FILTER");
        var search = query.Search?.Trim();
        BillingActor.Require(search is null || search.Length <= 100 && !search.Any(char.IsControl), 400, "INVALID_FINANCE_FILTER");
        BillingActor.Require(query.FromDate.HasValue == query.ToDate.HasValue, 400, "INVALID_FINANCE_PERIOD");
        DateTimeOffset? from = null, to = null;
        if (query.FromDate is { } start && query.ToDate is { } end)
        {
            BillingActor.Require(start > DateOnly.MinValue && start <= end && end.DayNumber - start.DayNumber < 366 && end < DateOnly.MaxValue,
                400, "INVALID_FINANCE_PERIOD");
            from = new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).ToUniversalTime();
            to = new DateTimeOffset(end.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).ToUniversalTime();
        }
        return store.ListAsync(new(query.TenantId, query.SourceType, query.Status, string.IsNullOrEmpty(search) ? null : search,
            from, to, query.DateField, query.Page, query.PageSize, query.UnlinkedPage), ct);
    }
    public async Task<FinanceInvoiceDetail> DetailAsync(Guid id, int attemptPage, int transactionPage, int pageSize, CancellationToken ct)
    {
        Authorize(); Page(attemptPage, pageSize); Page(transactionPage, pageSize);
        BillingActor.Require(id != Guid.Empty, 400, "INVALID_INVOICE_ID");
        return await store.DetailAsync(id, attemptPage, transactionPage, pageSize, ct)
            ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
    }
    public static decimal Remaining(Invoice invoice) => invoice.Status == InvoiceStatus.ISSUED
        ? Math.Max(0, invoice.TotalAmount - invoice.PaidAmount) : 0;
    // This is action availability, not permission to bypass PayOS closure or invoice version checks.
    public static bool CanCancel(Invoice invoice) => invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION &&
        invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId is null && invoice.PaidAmount == 0 &&
        invoice.Status is InvoiceStatus.DRAFT or InvoiceStatus.ISSUED;
}
